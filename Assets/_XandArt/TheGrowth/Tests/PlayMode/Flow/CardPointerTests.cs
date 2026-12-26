using System.Collections;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Expeditions;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.Slots;
using TheGrowth.UI.Cards;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Карты под указателем в настоящей сцене экспедиции. Мышь: наведение, перетаскивание способности на поле, возврат
    /// правой кнопкой, осмотр. Касание: выделение и ход тапами, сдвиг камеры, осмотр. Мышь и тачскрин - виртуальные устройства.
    /// </summary>
    public sealed class CardPointerTests : ExpeditionSceneFixture
    {
        private VirtualInput m_Input;
        private Mouse m_Mouse;

        // Только в тестах касания
        private Touchscreen m_Screen;

        private CardInteraction Interaction => Flow.Location.Get<CardInteraction>();
        private CardInspection Inspection => Flow.Session.Get<CardInspection>();
        private static LocationCamera LocationCamera => Object.FindFirstObjectByType<LocationCamera>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Input = new VirtualInput();
            m_Mouse = InputSystem.AddDevice<Mouse>("Test Mouse");

            // Не у края экрана: камера стоит
            InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = new Vector2(Screen.width, Screen.height) * 0.5f });

            yield return EnterExpedition();
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(m_Mouse);
            if (m_Screen != null)
                InputSystem.RemoveDevice(m_Screen);

            m_Screen = null;
            m_Input.Dispose();
        }

        [UnityTest]
        public IEnumerator DragAbility_ToAllowedSlot_Plays()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var charges = GetCharges(card);
            yield return Point(GetScreenPoint(card));
            Assert.AreSame(card, Interaction.Hovered);

            yield return Press(GetScreenPoint(card));
            Assert.AreSame(card, Interaction.Held);

            var target = GetScreenPoint(GetNearestTarget(card));
            yield return Press(target);
            yield return Point(target);

            Assert.IsNull(Interaction.Held);
            yield return WaitUntil(() => Flow.Session.Get<ExpeditionSystem>().CanAct);
            Assert.AreEqual(charges - 1, GetCharges(card), "the ability is used");
        }

        // Между обновлениями физики рука уезжает вместе с камерой
        [UnityTest]
        public IEnumerator CameraMoved_CardUnderPointerFound()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var fixedDeltaTime = Time.fixedDeltaTime;
            Time.fixedDeltaTime = 10f;
            try
            {
                yield return Point(new Vector2(Screen.width, Screen.height) * 0.5f);
                LocationCamera.transform.position += Vector3.right * 2f;
                yield return Point(GetScreenPoint(card));

                Assert.AreSame(card, Interaction.Hovered);
            }
            finally
            {
                Time.fixedDeltaTime = fixedDeltaTime;
            }
        }

        [UnityTest]
        public IEnumerator RightButton_ReturnsCard()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var charges = GetCharges(card);
            var target = GetScreenPoint(GetNearestTarget(card));
            yield return Press(GetScreenPoint(card));
            yield return Press(target);

            yield return Send(new MouseState { position = target }
                .WithButton(MouseButton.Left)
                .WithButton(MouseButton.Right));
            Assert.IsNull(Interaction.Held);
            yield return Point(target);

            Assert.AreSame(Slots.Expedition.Hand, Slots.GetSlot(card));
            Assert.AreEqual(charges, GetCharges(card));
        }

        [UnityTest]
        public IEnumerator OtherDeviceMoves_CardStaysHeld()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            yield return Press(GetScreenPoint(card));

            var other = InputSystem.AddDevice<Mouse>("Other Mouse");
            var target = GetScreenPoint(GetNearestTarget(card));
            InputSystem.QueueStateEvent(other, new MouseState { position = target });
            yield return null;
            yield return null;
            var held = Interaction.Held;
            InputSystem.RemoveDevice(other);

            Assert.AreSame(card, held);
        }

        [UnityTest]
        public IEnumerator Inspect_RotatesAndClosesByTap()
        {
            var hero = Slots.Expedition.Hero;
            var center = new Vector2(Screen.width, Screen.height) * 0.5f;
            var side = center + Vector2.right * (Screen.height * 0.2f);
            yield return Send(new MouseState { position = GetScreenPoint(hero) }.WithButton(MouseButton.Right));
            Assert.AreSame(hero, Inspection.Card);
            Assert.IsNotNull(Object.FindFirstObjectByType<CardInspectView>());

            yield return Point(center);
            yield return Press(center);
            yield return Press(side);
            yield return Point(side);
            Assert.AreNotEqual(Quaternion.identity, Presenter.FindCard(hero).Tilt.localRotation);
            Assert.AreSame(hero, Inspection.Card, "a drag does not close");

            yield return Press(side);
            yield return Point(side);
            Assert.IsNull(Inspection.Card);
            Assert.IsNull(Interaction.Held);
        }

        [UnityTest]
        public IEnumerator Touch_LongPressInspects_ReleaseDoesNotClose()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var position = GetScreenPoint(card);
            yield return Tap(position);
            Assert.AreSame(card, Interaction.Selected);

            yield return Touch(TouchPhase.Began, position);
            yield return WaitUntil(() => Inspection.Card == card);
            Assert.IsNull(Interaction.Selected);

            yield return Touch(TouchPhase.Ended, position);
            Assert.AreSame(card, Inspection.Card);

            yield return Tap(new Vector2(Screen.width * 0.5f + Screen.height * 0.2f, Screen.height * 0.5f));
            Assert.IsNull(Inspection.Card);
            Assert.IsNull(Interaction.Held);
        }

        [UnityTest]
        public IEnumerator Tap_RaisesCard_TapOnTargetPlays()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var charges = GetCharges(card);
            yield return Tap(GetScreenPoint(card));
            Assert.AreSame(card, Interaction.Selected);
            yield return WaitUntil(() => Presenter.FindCard(card).Reaction.localPosition.y > 0.1f);

            var target = GetNearestTarget(card);
            yield return Tap(GetScreenPoint(target));

            Assert.IsNull(Interaction.Selected);
            yield return WaitUntil(() => Flow.Session.Get<ExpeditionSystem>().CanAct);
            Assert.AreEqual(charges - 1, GetCharges(card), "the ability is used");
        }

        // Клетка без коллайдера, за ней - объект сцены: ход важнее клика; мимо клеток объект доступен
        [UnityTest]
        public IEnumerator Tap_SceneObjectBehindSlot_SelectedCardPlaysFirst()
        {
            var view = AddTable();
            try
            {
                var clicks = 0;
                Flow.Session.Scripts.BecameIdle += () => clicks++;

                // Герой на пустые клетки не ходит, способность - ходит
                var card = Slots.Expedition.Hand.Entities.Single(item => item.Model.Id == "Vision");
                var charges = GetCharges(card);
                var heroSlot = Slots.GetSlot(Slots.Expedition.Hero);
                var center = new Vector2(Screen.width, Screen.height) * 0.5f;
                var slot = Flow.Session.Get<ExpeditionSystem>()
                    .GetAllowedMoves(card)
                    .Where(item => item != heroSlot)
                    .OrderBy(item => Vector2.Distance(GetScreenPoint(Presenter.FindSlot(item.Id)), center))
                    .First();
                var target = Presenter.FindSlot(slot.Id);
                foreach (var item in slot.Entities.ToList())
                    Slots.Move(item, Slots.Expedition.Deck);

                yield return Tap(GetScreenPoint(card));
                Assert.AreSame(card, Interaction.Selected);
                Assert.IsTrue(target.IsHighlighted, "the cell is empty and allowed");

                // Объект над картами в стороне от допустимых клеток
                PlaceOnScreen(view, new Vector2(Screen.width * 0.1f, Screen.height * 0.9f), height: 1f);
                yield return Tap(GetScreenPoint(view));
                Assert.AreEqual(1, clicks, "the object is clicked");
                Assert.AreSame(card, Interaction.Selected);

                var cell = GetScreenPoint(target);
                PlaceOnScreen(view, cell, height: -1f);

                // Убранная карта еще летит в колоду
                yield return WaitUntil(() => FindObject(cell) == view);
                yield return Tap(cell);
                Assert.IsNull(Interaction.Selected);
                yield return WaitUntil(() => Flow.Session.Get<ExpeditionSystem>().CanAct);
                Assert.AreEqual(charges - 1, GetCharges(card), "the ability is used");
            }
            finally
            {
                view.OnLocationDispose();
                Object.Destroy(view.gameObject);
            }
        }

        // Скрипт стола заканчивается сразу: монстра в этой сцене нет
        private SceneObjectView AddTable()
        {
            var view = GameObject.CreatePrimitive(PrimitiveType.Cube).AddComponent<SceneObjectView>();
            view.Set(Content.GetAll<EntityModel>().Single(model => model.Id == "TestTable"), null, null);
            Flow.Location.Container.InjectAt(typeof(SceneObjectView), view);
            view.OnLocationInit();
            return view;
        }

        private static SceneObjectView FindObject(Vector2 point)
        {
            var camera = LocationCamera.Camera;
            return new PointerRaycaster().Find(camera.ScreenPointToRay(point), camera.farClipPlane).Object as SceneObjectView;
        }

        // На луче точки экрана, на высоте над полем
        private static void PlaceOnScreen(SceneObjectView view, Vector2 point, float height)
        {
            var ray = LocationCamera.Camera.ScreenPointToRay(point);
            view.transform.position = ray.GetPoint((height - ray.origin.y) / ray.direction.y);
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator TouchDrag_FromCard_MovesCamera_SelectionStays()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            yield return Tap(GetScreenPoint(card));

            var from = GetScreenPoint(card);
            var to = from + new Vector2(0.2f, 0.3f) * Screen.height;
            var point = GetFieldPoint(from);
            yield return Touch(TouchPhase.Began, from);
            yield return Touch(TouchPhase.Moved, to);
            Assert.IsNull(Interaction.Held);
            var screenPoint = GetScreenPoint(point);
            Assert.Less(Vector2.Distance(to, screenPoint), 1f, "the field point stays under the finger");

            yield return Touch(TouchPhase.Ended, to);
            screenPoint = GetScreenPoint(point);
            Assert.Less(Vector2.Distance(to, screenPoint), 1f, "no inertia");
            Assert.AreSame(card, Interaction.Selected);
        }

        [UnityTest]
        public IEnumerator Touch_AtScreenEdge_CameraStays()
        {
            var camera = LocationCamera.transform;
            var position = camera.position;

            yield return Touch(TouchPhase.Began, new Vector2(5f, Screen.height * 0.5f));
            yield return null;

            Assert.AreEqual(position, camera.position);
        }

        [UnityTest]
        public IEnumerator SecondFinger_Ignored()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            var position = GetScreenPoint(card);
            var other = new Vector2(Screen.width, Screen.height) * 0.5f;
            var camera = LocationCamera.transform;
            var cameraPosition = camera.position;
            yield return Touch(TouchPhase.Began, position);
            yield return Touch(TouchPhase.Began, other, id: 2);
            yield return Touch(TouchPhase.Moved, other * 1.2f, id: 2);

            yield return Touch(TouchPhase.Ended, position);
            Assert.AreSame(card, Interaction.Selected, "the tap ends with the first finger");

            yield return Touch(TouchPhase.Moved, other, id: 2);
            yield return Touch(TouchPhase.Ended, other, id: 2);
            Assert.AreSame(card, Interaction.Selected);
            Assert.AreEqual(cameraPosition, camera.position);
        }

        [UnityTest]
        public IEnumerator MouseMoved_Deselects()
        {
            var card = Slots.Expedition.Hand.Entities[0];
            yield return Tap(GetScreenPoint(card));
            Assert.AreSame(card, Interaction.Selected);

            yield return Point(new Vector2(Screen.width, Screen.height) * 0.4f);

            Assert.IsNull(Interaction.Selected);
        }

        private int GetCharges(Entity card)
        {
            Assert.IsTrue(Flow.Session.Get<VariableCatalog>().TryGet("charges", out VariableDeclaration charges));
            return card.Variables.Get<int>(charges);
        }

        private SlotView GetNearestTarget(Entity card)
        {
            var center = LocationCamera.transform.position;
            return Flow.Session.Get<ExpeditionSystem>()
                .GetAllowedMoves(card)
                .Select(slot => Presenter.FindSlot(slot.Id))
                .OrderBy(view => Vector3.Distance(view.transform.position, center))
                .First();
        }

        private Vector2 GetScreenPoint(Entity card)
        {
            return GetScreenPoint(Presenter.FindCard(card));
        }

        private static Vector2 GetScreenPoint(Component target)
        {
            return GetScreenPoint(target.transform.position);
        }

        private static Vector2 GetScreenPoint(Vector3 point)
        {
            return LocationCamera.Camera.WorldToScreenPoint(point);
        }

        private static Vector3 GetFieldPoint(Vector2 position)
        {
            var ray = LocationCamera.Camera.ScreenPointToRay(position);
            return ray.GetPoint(-ray.origin.y / ray.direction.y);
        }

        private IEnumerator Tap(Vector2 position)
        {
            yield return Touch(TouchPhase.Began, position);
            yield return Touch(TouchPhase.Ended, position);
        }

        private IEnumerator Touch(TouchPhase phase, Vector2 position, int id = 1)
        {
            m_Screen ??= InputSystem.AddDevice<Touchscreen>("Test Screen");
            InputSystem.QueueStateEvent(m_Screen, new TouchState { touchId = id, phase = phase, position = position });
            yield return null;
            yield return null;
        }

        private IEnumerator Point(Vector2 position)
        {
            return Send(new MouseState { position = position });
        }

        private IEnumerator Press(Vector2 position)
        {
            return Send(new MouseState { position = position }.WithButton(MouseButton.Left));
        }

        // Событие обрабатывается в начале следующего кадра
        private IEnumerator Send(MouseState state)
        {
            InputSystem.QueueStateEvent(m_Mouse, state);
            yield return null;
            yield return null;
        }
    }
}
