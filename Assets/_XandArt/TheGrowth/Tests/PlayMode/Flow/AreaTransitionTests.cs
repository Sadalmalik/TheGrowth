using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Core.Content;
using TheGrowth.Core.Scripting;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Переход между областями настоящих сцен командой <c>enter area</c>. Ещё две области создаются кодом в загруженной сцене
    /// хаба и экспедиции, последними в иерархии: лежащая плоскость, камера экспедиции.
    /// </summary>
    public sealed class AreaTransitionTests : ExpeditionSceneFixture
    {
        private const string HubScene = "TestHub";
        private const string ExpeditionScene = "TestLocation";
        private const string TableId = "Test Table";
        private const string ShelfId = "Test Shelf";

        private static readonly Vector3 TablePosition = new Vector3(100f, 0f, 0f);

        private VirtualInput m_Input;

        private LocationAreas Areas => Flow.Location.Get<LocationAreas>();
        private LocationSystem Locations => Flow.Session.Get<LocationSystem>();
        private InputService Input => Flow.Location.Get<InputService>();

        [SetUp]
        public void SetUp()
        {
            m_Input = new VirtualInput();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            m_Input.Dispose();
        }

        // До создания области локации
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name is not (HubScene or ExpeditionScene))
                return;

            var root = LocationRoot.Find(scene.GetRootGameObjects(), scene.name);
            AddArea(root, TableId, TablePosition);
            AddArea(root, ShelfId, -TablePosition);
        }

        private void AddArea(LocationRoot root, string id, Vector3 position)
        {
            var area = new GameObject(id).AddComponent<CameraArea>();
            area.transform.SetParent(root.transform, worldPositionStays: false);
            area.transform.position = position;
            var camera = Content.GetSingle<LocationViewConfig>().GetEntry(LocationType.Expedition).Camera;
            area.Set(id, Vector2.zero, Vector2.one * 10f, camera);
        }

        [UnityTest]
        public IEnumerator EnterArea_CameraChangesUnderFade_InputClosed()
        {
            yield return EnterHub();
            var room = Areas.Camera;
            var roomId = Areas.Current.Id;

            var transition = EnterArea(TableId);
            Assert.AreSame(room, Areas.Camera, "the fade is first");
            bool wasFaded = false;
            while (!transition.IsFinished)
            {
                Assert.IsTrue(Input.IsBlocked);
                Assert.IsFalse(Flow.Location.Get<SceneObjectInteraction>().IsActive);
                Assert.IsFalse(Flow.CanSave);
                Assert.AreEqual(1, CountCameras());
                var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
                wasFaded |= canvases.Any(canvas => canvas.name == "Screen Fade");
                yield return null;
            }

            Assert.IsTrue(wasFaded);
            Assert.AreEqual(TableId, Areas.Current.Id);
            Assert.AreEqual(TablePosition, Areas.Camera.transform.position);
            Assert.IsFalse(room.gameObject.activeSelf);
            Assert.IsFalse(Input.IsBlocked);
            Assert.IsTrue(Flow.CanSave);

            var back = EnterArea(roomId);
            yield return WaitUntil(() => back.IsFinished);
            Assert.AreSame(room, Areas.Camera);
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_SameArea_WithoutTransition()
        {
            yield return EnterHub();
            var transition = EnterArea(TableId);
            yield return WaitUntil(() => transition.IsFinished);
            var save = SaveGameRequest.Manual();
            yield return Flow.Request(save).ToCoroutine();
            var session = Flow.Session;

            Flow.Request(new LoadGameRequest(save.Saved.SlotId)).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, Location: { } } && Flow.Session != session);

            Assert.AreEqual(TableId, Areas.Current.Id);
            Assert.AreEqual(TablePosition, Areas.Camera.transform.position);
            Assert.AreEqual(1, CountCameras());
            yield return WaitUntil(() => !Flow.IsTransitioning);
        }

        [UnityTest]
        public IEnumerator ExpeditionAndBack_StartArea()
        {
            yield return EnterHub();
            var start = Areas.Current.Id;
            var transition = EnterArea(TableId);
            yield return WaitUntil(() => transition.IsFinished);

            yield return Flow.Request(new EnterLocationRequest("TestLocation")).ToCoroutine();
            yield return Flow.Request(new EnterLocationRequest("TestHub")).ToCoroutine();

            Assert.AreEqual(start, Areas.Current.Id);
        }

        [UnityTest]
        public IEnumerator ExitToMenu_DuringTransition()
        {
            yield return EnterHub();
            var input = Input;
            var transition = EnterArea(TableId);
            yield return null;
            Assert.IsFalse(transition.IsFinished);

            yield return Flow.Request(new ExitToMenuRequest()).ToCoroutine();

            Assert.AreEqual(FlowState.MainMenu, Flow.State);
            Assert.IsTrue(transition.IsFinished);
            Assert.IsFalse(input.Blockers.Any(blocker => blocker is AreaAnimator));
        }

        // Скрипты сразу: видно область последней команды
        [UnityTest]
        public IEnumerator SimultaneousTransitions_LastAreaStays([Values(2, 3)] int count)
        {
            yield return EnterHub();
            var room = Areas.Current.Id;
            var names = Enumerable.Range(0, count).Select(i => i % 2 == 0 ? TableId : room).ToArray();

            var transitions = names.Select(EnterArea).ToArray();
            yield return WaitUntil(() => transitions.All(transition => transition.IsFinished));

            Assert.AreEqual(names.Last(), Areas.Current.Id);
            Assert.AreEqual(names.Last(), Locations.Area);
            Assert.AreEqual(1, CountCameras());
            Assert.IsFalse(Input.IsBlocked);
        }

        [UnityTest]
        public IEnumerator SameAreaTwice_SecondWaitsForTransition()
        {
            yield return EnterHub();
            var first = EnterArea(TableId);
            var second = EnterArea(TableId);
            while (!first.IsFinished)
            {
                Assert.IsFalse(second.IsFinished);
                yield return null;
            }

            yield return WaitUntil(() => second.IsFinished);
            Assert.AreEqual(TableId, Areas.Current.Id);
            Assert.IsFalse(Input.IsBlocked);

            var third = EnterArea(TableId);
            Assert.IsTrue(third.IsFinished, "already there");
        }

        // Мышь лежит: точка геймпада остается и у новой камеры, и у той, под которой мышь была в другом месте
        [UnityTest]
        public IEnumerator Gamepad_CursorKeptInOtherArea()
        {
            var mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            var gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            try
            {
                yield return EnterExpedition();
                var cursor = Flow.Location.Get<GamepadCursor>();
                var center = new Vector2(Screen.width, Screen.height) * 0.5f;
                yield return Send(mouse, new MouseState { position = center });
                yield return Send(gamepad, new GamepadState { leftStick = Vector2.right });
                yield return Send(gamepad, new GamepadState());
                Assert.IsNotNull(cursor.Position);

                yield return Enter(TableId);
                Assert.IsNotNull(cursor.Position);

                yield return Send(mouse, new MouseState { position = center * 1.5f });
                Assert.IsNull(cursor.Position, "the mouse is used");

                yield return Enter(ShelfId);
                yield return Send(mouse, new MouseState { position = center });
                cursor.MoveTo(center);
                yield return Enter(TableId);
                Assert.IsNotNull(cursor.Position);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(gamepad);
            }
        }

        // И несколько кадров после перехода
        private IEnumerator Enter(string areaId)
        {
            var transition = EnterArea(areaId);
            yield return WaitUntil(() => transition.IsFinished);
            Assert.AreEqual(areaId, Areas.Current.Id);
            yield return null;
            yield return null;
        }

        // Событие обрабатывается в начале следующего кадра
        private static IEnumerator Send<TState>(InputDevice device, TState state) where TState : struct, IInputStateTypeInfo
        {
            InputSystem.QueueStateEvent(device, state);
            yield return null;
            yield return null;
        }

        private IEnumerator EnterHub()
        {
            Flow.Request(new NewGameRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });
        }

        private ScriptExecution EnterArea(string areaId)
        {
            var command = new EnterAreaCommand { Area = areaId };
            var runner = Flow.Session.Scripts;
            ScriptExecution execution = null;
            runner.RunCode(
                "test",
                own =>
                {
                    execution = own.Execution;
                    return command.Execute(own);
                },
                runner.RootContext,
                Locations.Scope).Forget();
            return execution;
        }

        private static int CountCameras()
        {
            return Object.FindObjectsByType<LocationCamera>(FindObjectsSortMode.None).Length;
        }
    }
}
