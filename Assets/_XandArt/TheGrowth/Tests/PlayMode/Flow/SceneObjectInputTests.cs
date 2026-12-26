using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Core.Scripting;
using TheGrowth.Game.Flow;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Клики и наведение по объектам хаба мышью, касанием и геймпадом. Объекты настоящие: монстр по клику играет разовую
    /// анимацию, портрет поворачивается под указателем. Декорации с коллайдерами стоят перед ними и за ними.
    /// </summary>
    public sealed class SceneObjectInputTests : ExpeditionSceneFixture
    {
        private const string MonsterId = "TestMonster";
        private const string PortraitId = "TestPortrait";
        private const string TableId = "TestTable";

        private VirtualInput m_Input;
        private Mouse m_Mouse;

        // Только в своих тестах
        private Touchscreen m_Screen;
        private Gamepad m_Gamepad;

        private SceneObjectInteraction Interaction => Flow.Location.Get<SceneObjectInteraction>();
        private ScriptRunner Runner => Flow.Session.Scripts;
        private bool IsClicked => Runner.ActiveExecutions.Any(execution => execution.Name == $"{MonsterId}.OnClicked");
        private static Vector2 Center => new Vector2(Screen.width, Screen.height) * 0.5f;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Input = new VirtualInput();
            m_Mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = Center });
            Flow.Request(new NewGameRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(m_Mouse);
            if (m_Screen != null)
                InputSystem.RemoveDevice(m_Screen);

            if (m_Gamepad != null)
                InputSystem.RemoveDevice(m_Gamepad);

            m_Screen = null;
            m_Gamepad = null;
            m_Input.Dispose();
        }

        [UnityTest]
        public IEnumerator Mouse_ClickOnRelease_ObjectBehindDecoration()
        {
            var monster = Find(MonsterId);
            var position = GetScreenPoint(monster);
            AddDecoration(monster);
            yield return Point(position);
            Assert.AreSame(monster, Interaction.Hovered);

            yield return Press(position);
            Assert.IsFalse(IsClicked, "the button is still down");

            yield return Point(position);
            Assert.IsTrue(IsClicked);
            Assert.IsNull(Interaction.Hovered, "the script is running");

            var execution = Runner.ActiveExecutions.Single();
            yield return Press(position);
            yield return Point(position);
            Assert.AreSame(execution, Runner.ActiveExecutions.Single(), "the second click is not accepted");
        }

        // Объект - только коллайдер над картинкой декорации; справа его закрывает колода, поэтому нажатие вверху слева
        [UnityTest]
        public IEnumerator Mouse_TableWithoutOwnPicture_Clicked()
        {
            var table = Find(TableId);
            Assert.IsTrue(table.TryGetBounds(out Bounds bounds));
            var camera = Object.FindFirstObjectByType<LocationCamera>().Camera;
            var offset = new Vector3(-bounds.extents.x, bounds.extents.y, 0f) * 0.5f;
            Vector2 position = camera.WorldToScreenPoint(bounds.center + offset);
            yield return Press(position);
            yield return Point(position);

            Assert.IsTrue(Runner.ActiveExecutions.Any(execution => execution.Name == $"{TableId}.OnClicked"));
        }

        [UnityTest]
        public IEnumerator Mouse_ShiftOrOtherObject_NotClick()
        {
            var monster = GetScreenPoint(Find(MonsterId));
            yield return Press(monster);
            yield return Press(monster + Vector2.up * (Screen.height * 0.05f));
            yield return Point(monster);
            Assert.IsFalse(IsClicked, "shifted");

            yield return Press(GetScreenPoint(Find(PortraitId)));
            yield return Point(monster);
            Assert.IsFalse(IsClicked, "pressed on another object");

            yield return Send(m_Mouse, new MouseState { position = monster }.WithButton(MouseButton.Right));
            yield return Point(monster);
            Assert.IsFalse(IsClicked, "the right button");
        }

        [UnityTest]
        public IEnumerator Mouse_PressedDuringScript_ReleaseIsNotClick()
        {
            var position = GetScreenPoint(Find(MonsterId));
            var gate = new UniTaskCompletionSource();
            Runner.RunCode("test", _ => gate.Task).Forget();
            yield return Press(position);
            gate.TrySetResult();
            yield return null;

            yield return Point(position);

            Assert.IsFalse(IsClicked);
        }

        [UnityTest]
        public IEnumerator Mouse_UIOverObject_NotClick()
        {
            var position = GetScreenPoint(Find(MonsterId));
            var canvas = new GameObject("Test Canvas", typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 1000;
            var image = new GameObject("Test Image", typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
            image.SetParent(canvas.transform, worldPositionStays: false);
            image.anchorMin = Vector2.zero;
            image.anchorMax = Vector2.one;
            try
            {
                yield return Point(position);
                Assert.IsTrue(EventSystem.current.IsPointerOverGameObject());
                Assert.IsNull(Interaction.Hovered);

                yield return Press(position);
                yield return Point(position);
                Assert.IsFalse(IsClicked);
            }
            finally
            {
                Object.Destroy(canvas);
            }
        }

        [UnityTest]
        public IEnumerator Mouse_InputBlocked_NotClick()
        {
            var position = GetScreenPoint(Find(MonsterId));
            yield return Point(position);
            Assert.IsNotNull(Interaction.Hovered);

            using (Flow.Location.Get<InputService>().Block(this))
            {
                yield return Press(position);
                Assert.IsNull(Interaction.Hovered);
                yield return Point(position);
                Assert.IsFalse(IsClicked);
            }
        }

        [UnityTest]
        public IEnumerator Hover_PictureTurnsAndReturns()
        {
            var portrait = Find(PortraitId);
            var home = portrait.Picture.Node.localRotation;
            yield return Point(GetScreenPoint(portrait));
            yield return WaitUntil(() => Quaternion.Angle(home, portrait.Picture.Node.localRotation) > 20f);
            Assert.AreSame(portrait, Interaction.Hovered);

            yield return Point(Center);
            yield return WaitUntil(() => Quaternion.Angle(home, portrait.Picture.Node.localRotation) < 0.1f);
        }

        [UnityTest]
        public IEnumerator Touch_TapClicks_DragMovesCamera()
        {
            m_Screen = InputSystem.AddDevice<Touchscreen>("Test Screen");
            var monster = Find(MonsterId);
            var position = GetScreenPoint(monster);
            yield return Touch(TouchPhase.Began, position);
            yield return Touch(TouchPhase.Moved, position + Vector2.right * (Screen.height * 0.1f));
            yield return Touch(TouchPhase.Ended, position + Vector2.right * (Screen.height * 0.1f));
            Assert.IsFalse(IsClicked);
            Assert.Greater(Vector2.Distance(position, GetScreenPoint(monster)), 1f, "the camera is moved");

            position = GetScreenPoint(monster);
            yield return Touch(TouchPhase.Began, position);
            Assert.IsNull(Interaction.Hovered, "no hover");
            yield return Touch(TouchPhase.Ended, position);
            Assert.IsTrue(IsClicked);
        }

        [UnityTest]
        public IEnumerator Gamepad_SelectsAndClicks()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            var monster = Find(MonsterId);
            var portrait = Find(PortraitId);
            Flow.Location.Get<GamepadCursor>().MoveTo(GetScreenPoint(portrait));
            yield return Step(Vector2.right);
            Assert.AreSame(portrait, Interaction.Hovered, "the nearest is first");

            yield return Step(Vector2.left);
            Assert.AreSame(monster, Interaction.Hovered);

            yield return Send(m_Gamepad, new GamepadState(GamepadButton.South));
            Assert.IsTrue(IsClicked);
            yield return Send(m_Gamepad, new GamepadState());
            Assert.IsNull(Interaction.Hovered);

            yield return WaitUntil(() => !IsClicked);
            yield return null;
            Assert.AreSame(monster, Interaction.Hovered, "the selection is kept");
        }

        // Область шире экрана; своего управления камерой у геймпада нет
        [UnityTest]
        public IEnumerator Gamepad_ObjectBeyondScreen_CameraComes()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            var monster = Find(MonsterId);
            var portrait = Find(PortraitId);
            var camera = Object.FindFirstObjectByType<LocationCamera>();
            Flow.Location.Get<GamepadCursor>().MoveTo(GetScreenPoint(portrait));
            yield return Step(Vector2.right);
            Assert.AreSame(portrait, Interaction.Hovered);

            monster.transform.position = portrait.transform.position + Vector3.right * 100f;
            Physics.SyncTransforms();
            yield return Step(Vector2.right);
            Assert.AreSame(portrait, Interaction.Hovered, "can't be seen from the area");

            monster.transform.position = portrait.transform.position + Vector3.right * 15f;
            Physics.SyncTransforms();
            var start = camera.transform.position;
            Assert.Greater(GetScreenPoint(monster).x, Screen.width);
            yield return Step(Vector2.right);
            Assert.AreSame(monster, Interaction.Hovered);

            yield return WaitUntil(() => GetScreenPoint(monster).x < Screen.width);
            Assert.Greater(camera.transform.position.x, start.x);
            Assert.AreSame(monster, Interaction.Hovered);
        }

        private SceneObjectView Find(string id)
        {
            return Flow.Location.Get<LocationRoot>().Behaviours
                .OfType<SceneObjectView>()
                .Single(view => view.Model.Id == id);
        }

        // Стена между камерой и объектом
        private static void AddDecoration(SceneObjectView view)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.name = "Test Wall";
            wall.transform.SetParent(view.transform.parent);
            wall.transform.position = view.transform.position + Vector3.back;
            wall.transform.localScale = Vector3.one * 20f;
        }

        private static Vector2 GetScreenPoint(SceneObjectView view)
        {
            var camera = Object.FindFirstObjectByType<LocationCamera>().Camera;
            return camera.WorldToScreenPoint(view.transform.position);
        }

        private IEnumerator Point(Vector2 position)
        {
            return Send(m_Mouse, new MouseState { position = position });
        }

        private IEnumerator Press(Vector2 position)
        {
            return Send(m_Mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
        }

        private IEnumerator Touch(TouchPhase phase, Vector2 position)
        {
            return Send(m_Screen, new TouchState { touchId = 1, phase = phase, position = position });
        }

        private IEnumerator Step(Vector2 direction)
        {
            yield return Send(m_Gamepad, new GamepadState { leftStick = direction });
            yield return Send(m_Gamepad, new GamepadState());
        }

        // Событие обрабатывается в начале следующего кадра
        private static IEnumerator Send<TState>(InputDevice device, TState state) where TState : struct, IInputStateTypeInfo
        {
            InputSystem.QueueStateEvent(device, state);
            yield return null;
            yield return null;
        }
    }
}
