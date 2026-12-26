using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Bootstrap;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.Slots;
using TheGrowth.UI.Hub;
using TheGrowth.UI.Root;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Инвентарь в настоящей сцене хаба с картами новой игры: мышь, касание, геймпад и клавиатура (виртуальные устройства),
    /// пауза, смена области, загрузка.
    /// </summary>
    public sealed class HubInventoryTests : ExpeditionSceneFixture
    {
        private const int Many = 40;
        private const string HubScene = "TestHub";
        private const string TableId = "Test Table";

        private VirtualInput m_Input;
        private Mouse m_Mouse;
        private Keyboard m_Keyboard;

        // Только в тестах этих устройств
        private Touchscreen m_Screen;
        private Gamepad m_Gamepad;

        private UIRootViewModel m_Root;
        private UIRootView m_View;

        private InventoryHand Inventory => Flow.Location.Get<InventoryHand>();
        private CardInteraction Interaction => Flow.Location.Get<CardInteraction>();
        private SceneObjectInteraction Objects => Flow.Location.Get<SceneObjectInteraction>();
        private LocationAreas Areas => Flow.Location.Get<LocationAreas>();
        private CardInspection Inspection => Flow.Session.Get<CardInspection>();
        private Slot Slot => Slots.Inventory;
        private Vector2 Center => new Vector2(Screen.width, Screen.height) * 0.5f;

        private InventoryLayout Layout => (InventoryLayout)Presenter.FindSlot(SlotIds.Inventory).Layout;
        private Vector2 DeckPoint => Areas.Camera.Camera.WorldToScreenPoint(Layout.Deck.position);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Input = new VirtualInput();
            m_Mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            m_Keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            var starter = Object.FindFirstObjectByType<GameStarter>();
            m_Root = starter.Global.Get<UIRootViewModel>();
            m_View = starter.UIRoot;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            Flow.Request(new NewGameRequest()).Forget();
            yield return WaitForHub();
            yield return MoveMouse(Center);
        }

        [TearDown]
        public void TearDown()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            foreach (var device in new InputDevice[] { m_Mouse, m_Keyboard, m_Screen, m_Gamepad })
            {
                if (device != null)
                    InputSystem.RemoveDevice(device);
            }

            m_Screen = null;
            m_Gamepad = null;
            m_Input.Dispose();
        }

        // Вторая область хаба - лежащая плоскость с камерой экспедиции
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != HubScene)
                return;

            var root = LocationRoot.Find(scene.GetRootGameObjects(), scene.name);
            var area = new GameObject(TableId).AddComponent<CameraArea>();
            area.transform.SetParent(root.transform, worldPositionStays: false);
            area.transform.position = new Vector3(100f, 0f, 0f);
            var camera = Content.GetSingle<LocationViewConfig>().GetEntry(LocationType.Expedition).Camera;
            area.Set(TableId, Vector2.zero, Vector2.one * 10f, camera);
        }

        private IEnumerator WaitForHub()
        {
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false });
        }

#region Mouse and keyboard

        [UnityTest]
        public IEnumerator Click_Opens_ClickOnEmptyPlaceCloses()
        {
            Assert.IsFalse(Inventory.IsOpen);
            Assert.IsNotEmpty(Slot.Entities);

            yield return Click(DeckPoint);
            Assert.IsTrue(Inventory.IsOpen);
            yield return WaitUntil(AreCardsInPlace);
            Assert.AreSame(Slot.Entities[0], Inventory.VisibleCards.First());

            yield return Click(DeckPoint);
            Assert.IsFalse(Inventory.IsOpen);
        }

        [UnityTest]
        public IEnumerator Escape_Closes_NextOpensPause()
        {
            yield return Click(DeckPoint);

            yield return PressEscape();
            Assert.IsFalse(Inventory.IsOpen);
            Assert.IsNull(m_Root.Pause.Value);

            yield return PressEscape();
            Assert.IsNotNull(m_Root.Pause.Value);
        }

        [UnityTest]
        public IEnumerator MenuButton_OpensPause_RowStays()
        {
            yield return Click(DeckPoint);
            var view = (HubView)m_View.GetView(m_Root.Hub.Value);

            yield return Click(view.MenuButton.targetGraphic.transform.position);
            Assert.IsNotNull(m_Root.Pause.Value);

            yield return Click(DeckPoint);
            Assert.IsTrue(Inventory.IsOpen, "not available under the pause");
        }

        [UnityTest]
        public IEnumerator Mouse_DragUp_TakesCard_ReleaseReturns()
        {
            yield return Open();
            var card = Slot.Entities[4];
            var point = GetScreenPoint(card);
            var order = Slot.Entities.ToArray();
            yield return MoveMouse(point);
            Assert.AreSame(card, Interaction.Hovered);

            yield return PressMouse(point);
            Assert.IsNull(Interaction.Held, "the direction is not known yet");
            yield return PressMouse(point + Vector2.up * (Screen.height * 0.1f));
            Assert.AreSame(card, Interaction.Held);

            yield return PressMouse(Center);
            yield return MoveMouse(Center);
            Assert.IsNull(Interaction.Held);
            CollectionAssert.AreEqual(order, Slot.Entities);
            yield return WaitUntil(AreCardsInPlace);
            Assert.Less(Vector2.Distance(point, GetScreenPoint(card)), 2f);
        }

        [UnityTest]
        public IEnumerator Escape_ReturnsHeldCard_RowStays()
        {
            yield return Open();
            var point = GetScreenPoint(Slot.Entities[4]);
            yield return PressMouse(point);
            yield return PressMouse(Center);
            Assert.IsNotNull(Interaction.Held);

            yield return PressEscape();

            Assert.IsNull(Interaction.Held);
            Assert.IsTrue(Inventory.IsOpen);
            Assert.IsNull(m_Root.Pause.Value);
        }

        [UnityTest]
        public IEnumerator Mouse_DragAside_AndWheel_Scroll()
        {
            yield return OpenMany();
            var card = Inventory.VisibleCards.ElementAt(3);
            var from = GetScreenPoint(card);
            var to = from + Vector2.left * (Screen.height * 0.2f);

            yield return PressMouse(from);
            yield return PressMouse(to);
            Assert.IsNull(Interaction.Held);
            Assert.That(GetScreenPoint(card).x, Is.EqualTo(to.x).Within(2f));

            yield return MoveMouse(to);
            yield return MoveMouse(Center);
            Assert.That(GetScreenPoint(card).x, Is.EqualTo(to.x).Within(2f), "the button is released");

            for (var i = 0; i < Many; i++)
                yield return Send(m_Mouse, new MouseState { position = Center, scroll = Vector2.down });

            Assert.Contains(Slot.Entities.Last(), Inventory.VisibleCards.ToList());
        }

        [UnityTest]
        public IEnumerator RightButton_InspectsOpenCard_NotDeck()
        {
            yield return Send(m_Mouse, new MouseState { position = DeckPoint }.WithButton(MouseButton.Right));
            Assert.IsNull(Inspection.Card);
            yield return MoveMouse(DeckPoint);

            yield return Open();
            var card = Slot.Entities[2];
            yield return Send(m_Mouse, new MouseState { position = GetScreenPoint(card) }.WithButton(MouseButton.Right));
            Assert.AreSame(card, Inspection.Card);

            yield return PressEscape();
            Assert.IsNull(Inspection.Card);
            Assert.IsTrue(Inventory.IsOpen);
        }

#endregion


#region Touch and gamepad

        [UnityTest]
        public IEnumerator Touch_OpensScrollsTakes_CameraStays()
        {
            m_Screen = InputSystem.AddDevice<Touchscreen>("Test Screen");
            AddCards();
            yield return Touch(TouchPhase.Began, DeckPoint);
            yield return Touch(TouchPhase.Ended, DeckPoint);
            Assert.IsTrue(Inventory.IsOpen);
            yield return WaitUntil(AreCardsInPlace);

            var camera = Areas.Camera.transform.position;
            var card = Inventory.VisibleCards.ElementAt(3);
            var from = GetScreenPoint(card);
            var to = from + Vector2.left * (Screen.height * 0.2f);
            yield return Touch(TouchPhase.Began, from);
            yield return Touch(TouchPhase.Moved, to);
            yield return Touch(TouchPhase.Ended, to);
            Assert.That(GetScreenPoint(card).x, Is.EqualTo(to.x).Within(2f));

            yield return Touch(TouchPhase.Began, to);
            yield return Touch(TouchPhase.Moved, to + Vector2.up * (Screen.height * 0.2f));
            Assert.AreSame(card, Interaction.Held);
            yield return Touch(TouchPhase.Ended, to + Vector2.up * (Screen.height * 0.2f));
            Assert.IsNull(Interaction.Held);
            Assert.AreSame(Slot, Slots.GetSlot(card));
            Assert.AreEqual(camera, Areas.Camera.transform.position);

            yield return WaitUntil(AreCardsInPlace);
            yield return Touch(TouchPhase.Began, GetScreenPoint(card));
            yield return WaitUntil(() => Inspection.Card == card);
        }

        [UnityTest]
        public IEnumerator Touch_AsideFromRow_MovesCamera()
        {
            m_Screen = InputSystem.AddDevice<Touchscreen>("Test Screen");
            yield return Open();
            var camera = Areas.Camera.transform.position;

            yield return Touch(TouchPhase.Began, Center);
            yield return Touch(TouchPhase.Moved, Center + Vector2.left * (Screen.height * 0.2f));

            Assert.AreNotEqual(camera, Areas.Camera.transform.position);
        }

        [UnityTest]
        public IEnumerator Gamepad_OpensSelectsScrollsTakes()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            AddCards();
            yield return ClickGamepad(GamepadButton.Select);
            Assert.IsTrue(Inventory.IsOpen);
            Assert.AreSame(Slot.Entities[0], Interaction.Hovered);

            var camera = Areas.Camera.transform.position;
            const int Steps = 20;
            for (var i = 0; i < Steps; i++)
                yield return StepGamepad(Vector2.right);

            Assert.AreSame(Slot.Entities[Steps], Interaction.Hovered);
            Assert.Contains(Slot.Entities[Steps], Inventory.VisibleCards.ToList());
            Assert.AreEqual(camera, Areas.Camera.transform.position, "the camera does not follow the row");

            yield return ClickGamepad(GamepadButton.South);
            Assert.AreSame(Slot.Entities[Steps], Interaction.Held);

            yield return ClickGamepad(GamepadButton.East);
            Assert.IsNull(Interaction.Held);
            Assert.IsTrue(Inventory.IsOpen, "the first press returns the card");

            yield return ClickGamepad(GamepadButton.East);
            Assert.IsFalse(Inventory.IsOpen);
            Assert.IsNull(Interaction.Hovered);
            Assert.IsNull(m_Root.Pause.Value);
        }

#endregion


#region Scene objects

        [UnityTest]
        public IEnumerator Click_Deck_ObjectBehindIsNotClicked()
        {
            var view = PlaceObject(DeckPoint);
            yield return MoveMouse(DeckPoint);
            Assert.IsNull(Objects.Hovered);

            yield return Click(DeckPoint);
            Assert.IsTrue(Inventory.IsOpen);
            Assert.IsFalse(Flow.Session.Scripts.HasGameplayRuns);

            // Карты уехали в ряд, место колоды пустое
            yield return WaitUntil(AreCardsInPlace);
            yield return MoveMouse(DeckPoint);
            Assert.AreSame(view, FindTarget(DeckPoint).Object, "nothing but the object is under the pointer");
            Assert.IsNull(Objects.Hovered);

            yield return Click(DeckPoint);
            Assert.IsFalse(Inventory.IsOpen);
            Assert.IsFalse(Flow.Session.Scripts.HasGameplayRuns);
        }

        [UnityTest]
        public IEnumerator Click_RowCard_ObjectBehindIsNotClicked_AsideIsClicked()
        {
            yield return Open();
            var card = Slot.Entities[4];
            PlaceObject(GetScreenPoint(card));
            yield return Click(GetScreenPoint(card));
            Assert.AreSame(card, Interaction.Hovered);
            Assert.IsNull(Objects.Hovered);
            Assert.IsFalse(Flow.Session.Scripts.HasGameplayRuns);

            var view = PlaceObject(Center);
            yield return MoveMouse(Center);
            Assert.AreSame(view, Objects.Hovered);
            yield return Click(Center);
            Assert.IsTrue(Flow.Session.Scripts.HasGameplayRuns, "objects are available with the row");
        }

        // Карта берется, когда указатель уже над объектом
        [UnityTest]
        public IEnumerator TakenRowCard_ObjectIsNotHovered()
        {
            yield return Open();
            var card = Slot.Entities[4];
            var view = PlaceObject(Center);
            yield return MoveMouse(Center);
            Assert.AreSame(view, Objects.Hovered);

            yield return MoveMouse(GetScreenPoint(card));
            yield return PressMouse(GetScreenPoint(card));
            yield return PressMouse(Center);
            Assert.AreSame(card, Interaction.Held);
            Assert.IsNull(Objects.Hovered);

            yield return MoveMouse(Center);
            Assert.IsNull(Interaction.Held);
            Assert.IsFalse(Flow.Session.Scripts.HasGameplayRuns, "the release is not a click");
        }

        [UnityTest]
        public IEnumerator Gamepad_FromRowToObjectAndBack()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            yield return ClickGamepad(GamepadButton.Select);
            yield return WaitUntil(AreCardsInPlace);
            var card = Slot.Entities[0];
            Assert.AreSame(card, Interaction.Hovered);
            var view = PlaceObject(GetScreenPoint(card) + Vector2.up * (Screen.height * 0.4f));

            yield return StepGamepad(Vector2.up);
            Assert.AreSame(view, Objects.Hovered);
            Assert.IsNull(Interaction.Hovered);

            yield return StepGamepad(Vector2.down);
            Assert.AreSame(card, Interaction.Hovered);
            Assert.IsNull(Objects.Hovered);
        }

        // Монстр на луче точки экрана, дальше ряда; остальные объекты хаба скрыты
        private SceneObjectView PlaceObject(Vector2 point)
        {
            var views = Flow.Location.Get<LocationRoot>().Behaviours.OfType<SceneObjectView>().ToList();
            var monster = views.Single(view => view.Model.Id == "TestMonster");
            foreach (var view in views)
                view.gameObject.SetActive(view == monster);

            const float Distance = 30f;
            monster.transform.position = Areas.Camera.Camera.ScreenPointToRay(point).GetPoint(Distance);
            Physics.SyncTransforms();
            return monster;
        }

        private PointerTarget FindTarget(Vector2 point)
        {
            var camera = Areas.Camera.Camera;
            return new PointerRaycaster().Find(camera.ScreenPointToRay(point), camera.farClipPlane);
        }

#endregion


#region Transitions

        [UnityTest]
        public IEnumerator EnterArea_Closes_CardsMoveToNewCamera()
        {
            yield return Open();

            bool isFinished = false;
            Flow.Session.Get<LocationSystem>().EnterArea(TableId).ContinueWith(() => isFinished = true).Forget();
            yield return WaitUntil(() => isFinished);

            Assert.AreEqual(TableId, Areas.Current.Id);
            Assert.IsFalse(Inventory.IsOpen);
            yield return Open();
            Assert.IsNotEmpty(Inventory.VisibleCards);
            foreach (var card in Inventory.VisibleCards)
            {
                var point = GetScreenPoint(card);
                Assert.That(point.x, Is.InRange(0f, Screen.width));
                Assert.That(point.y, Is.InRange(0f, Screen.height * 0.3f));
            }
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_Closed()
        {
            yield return Open();
            var ids = Slot.Entities.Select(card => card.Model.Id).ToArray();
            var save = SaveGameRequest.Manual();
            yield return Flow.Request(save).ToCoroutine();
            var session = Flow.Session;

            Flow.Request(new LoadGameRequest(save.Saved.SlotId)).Forget();
            yield return WaitUntil(() => Flow.Session != session && Flow.State == FlowState.Hub && !Flow.IsTransitioning);

            Assert.IsFalse(Inventory.IsOpen);
            CollectionAssert.AreEqual(ids, Slot.Entities.Select(card => card.Model.Id));
            Assert.IsTrue(Slot.Entities.All(card => Presenter.FindCard(card) != null));
        }

#endregion


#region Animation

        // Конец длинного ряда не ждет, пока уедут карты, которых не видно
        [UnityTest]
        public IEnumerator Close_ScrolledToEnd_VisibleCardsMoveSoon()
        {
            yield return OpenMany();
            Inventory.ScrollByWheel(-1000f);
            yield return WaitUntil(AreCardsInPlace);
            var visible = Inventory.VisibleCards.Select(Presenter.FindCard).ToArray();
            var positions = visible.Select(card => card.transform.localPosition).ToArray();

            Inventory.Toggle();
            yield return new WaitForSeconds(0.3f);

            for (var i = 0; i < visible.Length; i++)
                Assert.AreNotEqual(positions[i], visible[i].transform.localPosition);

            yield return WaitUntil(() => AreCardsInPlace() && AreTurned(isFaceUp: false));
        }

        private bool AreTurned(bool isFaceUp)
        {
            var rotation = CardView.GetFlipRotation(isFaceUp);
            return Slot.Entities.All(card => Quaternion.Angle(rotation, Presenter.FindCard(card).Flip.localRotation) < 0.1f);
        }

        // Ряд свернут, пока карты ждут очереди и поворачиваются
        [UnityTest]
        public IEnumerator ClosedWhileOpening_AllShowBacks()
        {
            AddCards();
            Inventory.Toggle();
            yield return new WaitForSeconds(0.1f);
            Inventory.Toggle();

            yield return WaitUntil(() => AreCardsInPlace() && AreTurned(isFaceUp: false));
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(AreTurned(isFaceUp: false));

            yield return Open();
            yield return WaitUntil(() => AreTurned(isFaceUp: true));
        }

        // Карту колоды скрипт переворачивает без анимации и не ждет
        [UnityTest]
        public IEnumerator TurnedInDeck_NotAwaited_StaysCovered()
        {
            var card = Slot.Entities[0];
            var flip = Presenter.FindCard(card).Flip;
            var rotation = flip.localRotation;

            var hiding = Flow.Session.Get<CardSystem>().SetFaceUp(card, false);
            Assert.IsTrue(hiding.Status.IsCompleted());
            yield return null;
            yield return null;
            Assert.AreEqual(rotation, flip.localRotation);

            yield return Open();
            Assert.AreEqual(rotation, flip.localRotation);

            var revealing = Flow.Session.Get<CardSystem>().SetFaceUp(card, true);
            Assert.IsFalse(revealing.Status.IsCompleted());
            yield return revealing.ToCoroutine();
            Assert.IsTrue(AreTurned(isFaceUp: true));
        }

#endregion


#region Cards

        private IEnumerator Open()
        {
            Inventory.Toggle();
            Assert.IsTrue(Inventory.IsOpen);
            yield return null;
            yield return WaitUntil(AreCardsInPlace);
        }

        private IEnumerator OpenMany()
        {
            AddCards();
            yield return Open();
        }

        private void AddCards()
        {
            while (Slot.Count < Many)
                Slots.Create(Slot.Entities[0].Model, Slot);
        }

        // Карты, ждущие очереди, еще не едут
        private bool AreCardsInPlace()
        {
            var thickness = Flow.Location.Get<CardViewPool>().Config.Thickness;
            for (var i = 0; i < Slot.Count; i++)
            {
                var pose = Layout.GetPose(i, Slot.Count, thickness);
                if (!Presenter.FindCard(Slot.Entities[i]).IsAt(pose))
                    return false;
            }

            return true;
        }

        private Vector2 GetScreenPoint(Entity card)
        {
            return Areas.Camera.Camera.WorldToScreenPoint(Presenter.FindCard(card).transform.position);
        }

#endregion


#region Input

        private IEnumerator Click(Vector2 position)
        {
            yield return MoveMouse(position);
            yield return PressMouse(position);
            yield return MoveMouse(position);
        }

        private IEnumerator MoveMouse(Vector2 position)
        {
            yield return Send(m_Mouse, new MouseState { position = position });
        }

        private IEnumerator PressMouse(Vector2 position)
        {
            yield return Send(m_Mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
        }

        private IEnumerator PressEscape()
        {
            yield return Send(m_Keyboard, new KeyboardState(Key.Escape));
            yield return Send(m_Keyboard, new KeyboardState());
        }

        private IEnumerator ClickGamepad(GamepadButton button)
        {
            yield return Send(m_Gamepad, new GamepadState(button));
            yield return Send(m_Gamepad, new GamepadState());
        }

        private IEnumerator StepGamepad(Vector2 direction)
        {
            yield return Send(m_Gamepad, new GamepadState { leftStick = direction });
            yield return Send(m_Gamepad, new GamepadState());
        }

        private IEnumerator Touch(TouchPhase phase, Vector2 position)
        {
            yield return Send(m_Screen, new TouchState { touchId = 1, phase = phase, position = position });
        }

        // Кадр на ввод и кадр на обработку
        private static IEnumerator Send<TState>(InputDevice device, TState state) where TState : struct, IInputStateTypeInfo
        {
            InputSystem.QueueStateEvent(device, state);
            yield return null;
            yield return null;
        }

#endregion
    }
}
