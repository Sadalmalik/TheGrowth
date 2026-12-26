using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Content;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Камера и рука в настоящих сценах: созданы при входе, вид как задан в сцене и префабе, смена хаб - экспедиция - хаб,
    /// ввод в хабе при свёрнутом инвентаре.
    /// </summary>
    public sealed class LocationViewTests : ExpeditionSceneFixture
    {
        private const string HubName = "TestHub";
        private const string ExpeditionName = "TestLocation";

        // Старт камеры в TestLocation
        private static readonly Vector3 FieldStart = new Vector3(1f, 0f, -4f);

        private VirtualInput m_Input;

        // Настоящая мышь у края окна не двигает камеру
        [SetUp]
        public void SetUp()
        {
            m_Input = new VirtualInput();
        }

        [TearDown]
        public void TearDown()
        {
            m_Input.Dispose();
        }

        [UnityTest]
        public IEnumerator Expedition_ViewFromScene_HandShowsCards()
        {
            yield return EnterExpedition();

            var camera = GetCamera();
            AssertView(camera, LocationType.Expedition);
            var hand = Presenter.FindSlot(SlotIds.Hand);
            Assert.AreSame(camera.ScreenNode, hand.transform.parent);
            var prefab = Content.GetSingle<LocationViewConfig>().GetEntry(LocationType.Expedition).Screen;
            Assert.AreEqual(prefab.transform.localPosition, hand.transform.localPosition);
            var cards = Slots.Expedition.Hand.Entities;
            Assert.IsNotEmpty(cards);
            foreach (var card in cards)
                Assert.AreSame(hand.transform, Presenter.FindCard(card).transform.parent);

            Assert.AreEqual(new Vector3(16f, 0f, 12f), MoveToBorder(camera, Vector2.one));
            Assert.AreEqual(new Vector3(-18f, 0f, -26f), MoveToBorder(camera, -Vector2.one));
        }

        [UnityTest]
        public IEnumerator HubExpeditionHub_OldObjectsDestroyed_OneCamera()
        {
            yield return EnterHub();
            var hubCamera = GetCamera();
            AssertHub(hubCamera);

            yield return EnterLocation(ExpeditionName, FlowState.Expedition);
            Assert.IsTrue(hubCamera == null, "the hub camera is destroyed");
            var camera = GetCamera();
            Assert.AreEqual(FieldStart, camera.transform.position);
            var hand = Presenter.FindSlot(SlotIds.Hand);
            Assert.IsNotNull(hand);

            yield return EnterLocation(HubName, FlowState.Hub);
            Assert.IsTrue(camera == null, "the expedition camera is destroyed");
            Assert.IsTrue(hand == null, "the hand is destroyed");
            AssertHub(GetCamera());
        }

        [UnityTest]
        public IEnumerator Enter_CameraIsNeverAtOrigin()
        {
            Flow.Request(new NewGameRequest(ExpeditionName)).Forget();
            var frames = 0;
            yield return WaitUntil(() =>
            {
                foreach (var camera in Object.FindObjectsByType<LocationCamera>(FindObjectsSortMode.None))
                {
                    Assert.AreEqual(FieldStart, camera.transform.position);
                    frames++;
                }

                return Flow.State == FlowState.Expedition && frames > 3;
            });
        }

        [UnityTest]
        public IEnumerator Hub_PointerTouchAndGamepad_CardsUntouched()
        {
            yield return EnterHub();
            var center = new Vector2(Screen.width, Screen.height) * 0.5f;
            var mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            var gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            var screen = InputSystem.AddDevice<Touchscreen>("Test Screen");
            try
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.one }.WithButton(MouseButton.Left));
                yield return Frames(5);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center }.WithButton(MouseButton.Right));
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = center });
                yield return Frames(2);

                foreach (var button in new[] { GamepadButton.South, GamepadButton.North, GamepadButton.West })
                {
                    InputSystem.QueueStateEvent(gamepad, new GamepadState { leftStick = Vector2.right }.WithButton(button));
                    yield return Frames(2);
                    InputSystem.QueueStateEvent(gamepad, new GamepadState());
                    yield return Frames(2);
                }

                yield return Touch(screen, TouchPhase.Began, center);
                yield return Touch(screen, TouchPhase.Moved, center * 1.5f);
                yield return Touch(screen, TouchPhase.Ended, center * 1.5f);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(gamepad);
                InputSystem.RemoveDevice(screen);
            }

            var interaction = Flow.Location.Get<CardInteraction>();
            Assert.IsNull(interaction.Hovered);
            Assert.IsNull(interaction.Held);
            Assert.IsNull(interaction.Selected);
        }

        private IEnumerator EnterHub()
        {
            Flow.Request(new NewGameRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });
        }

        private IEnumerator EnterLocation(string locationId, FlowState state)
        {
            Flow.Request(new EnterLocationRequest(locationId)).Forget();
            yield return WaitUntil(() => !Flow.IsTransitioning);
            Assert.AreEqual(state, Flow.State);
        }

        // Единственная камера локации; кроме нее - только камера меню сцены Main
        private static LocationCamera GetCamera()
        {
            Assert.That(Camera.allCameras.Select(camera => camera.name), Is.EquivalentTo(new[] { "MenuCamera", "Camera" }));
            return Object.FindObjectsByType<LocationCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
        }

        private void AssertHub(LocationCamera camera)
        {
            AssertView(camera, LocationType.Hub);
            var slot = Object.FindObjectsByType<SlotView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            Assert.AreEqual(SlotIds.Inventory, slot.SlotId);
            Assert.IsTrue(slot.transform.IsChildOf(camera.ScreenNode));
        }

        // Старт - из сцены, вид - из префаба: их числа настраивает дизайнер
        private void AssertView(LocationCamera location, LocationType type)
        {
            var area = Object.FindObjectsByType<CameraArea>(FindObjectsSortMode.None).Single();
            Assert.AreEqual(area.ToWorld(area.Clamp(Vector3.zero)), location.transform.position);

            var prefab = Content.GetSingle<LocationViewConfig>().GetEntry(type).Camera;
            var expected = GetLocalPose(prefab);
            var actual = GetLocalPose(location);
            Assert.Less(Vector3.Distance(expected.position, actual.position), 0.0001f, $"{actual.position}");
            Assert.Less(Quaternion.Angle(expected.rotation, actual.rotation), 0.1f);
        }

        private static Pose GetLocalPose(LocationCamera location)
        {
            var camera = location.Camera.transform;
            return new Pose(
                location.transform.InverseTransformPoint(camera.position),
                Quaternion.Inverse(location.transform.rotation) * camera.rotation);
        }

        private static Vector3 MoveToBorder(LocationCamera camera, Vector2 direction)
        {
            for (var i = 0; i < 1000; i++)
                camera.Move(direction, 1f / 60f);

            return camera.transform.position;
        }

        private static IEnumerator Touch(Touchscreen screen, TouchPhase phase, Vector2 position)
        {
            InputSystem.QueueStateEvent(screen, new TouchState { touchId = 1, phase = phase, position = position });
            yield return Frames(2);
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++)
                yield return null;
        }
    }
}
