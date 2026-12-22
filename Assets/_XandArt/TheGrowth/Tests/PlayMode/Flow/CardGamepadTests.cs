using System.Collections;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.PlayMode.Flow
{
    // Карты с геймпада в настоящей сцене экспедиции: ход, возврат карты, осмотр, пропуск хода, переход к мыши и обратно
    public sealed class CardGamepadTests : ExpeditionSceneFixture
    {
        private VirtualInput m_Input;
        private Gamepad m_Gamepad;
        private Mouse m_Mouse;

        private CardInteraction Interaction => Flow.Location.Get<CardInteraction>();
        private ExpeditionSystem Expedition => Flow.Session.Get<ExpeditionSystem>();
        private CardInspection Inspection => Flow.Session.Get<CardInspection>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Input = new VirtualInput();
            m_Mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            m_Gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            yield return EnterExpedition();
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(m_Gamepad);
            InputSystem.RemoveDevice(m_Mouse);
            m_Input.Dispose();
        }

        [UnityTest]
        public IEnumerator Turn_OnlyWithGamepad()
        {
            yield return Take();
            var card = Interaction.Held;
            var target = GetNearestTarget(card);
            Slot playedTo = null;
            Slots.Moved += moved => playedTo ??= moved.Entity == card ? moved.To : null;

            yield return LeadTo(target);
            yield return Click(GamepadButton.South);

            Assert.IsNull(Interaction.Held);
            Assert.AreSame(target, playedTo, "the card is played to the slot under it");
            yield return WaitUntil(() => Expedition.CanAct);
        }

        [UnityTest]
        public IEnumerator DropOnForbiddenPlace_CardReturns()
        {
            yield return Take();
            var card = Interaction.Held;
            var from = Slots.GetSlot(card);
            var turn = Expedition.TurnNumber;

            // Карту не вели: под ней нет допустимого слота
            yield return Click(GamepadButton.South);

            Assert.IsNull(Interaction.Held);
            Assert.AreSame(from, Slots.GetSlot(card));
            Assert.AreEqual(turn, Expedition.TurnNumber);
            Assert.IsTrue(Expedition.CanAct);
        }

        [UnityTest]
        public IEnumerator Held_EastReturns_WestDoesNotSkipTurn()
        {
            yield return Take();
            var turn = Expedition.TurnNumber;

            yield return Click(GamepadButton.West);
            Assert.IsNotNull(Interaction.Held);
            Assert.AreEqual(turn, Expedition.TurnNumber);

            yield return Click(GamepadButton.East);
            Assert.IsNull(Interaction.Held);
        }

        [UnityTest]
        public IEnumerator Held_PauseReturnsCard_ContinueDoesNotTake()
        {
            yield return Take();

            yield return Click(GamepadButton.Start);
            Assert.IsNull(Interaction.Held);
            Assert.IsFalse(Interaction.IsActive);

            yield return Click(GamepadButton.South);
            yield return WaitUntil(() => Interaction.IsActive);
            Assert.IsNull(Interaction.Held);
        }

        [UnityTest]
        public IEnumerator Held_MousePressReturnsCard_MoveDoesNot()
        {
            yield return Take();
            var position = new Vector2(5f, Screen.height * 0.5f);

            yield return SendMouse(new MouseState { position = position });
            Assert.IsNotNull(Interaction.Held);

            yield return SendMouse(new MouseState { position = position }.WithButton(MouseButton.Left));
            Assert.IsNull(Interaction.Held);
        }

        [UnityTest]
        public IEnumerator Held_OtherGamepadIgnored_RemovedReturnsCard()
        {
            yield return Take();
            var card = Interaction.Held;
            var other = InputSystem.AddDevice<Gamepad>("Other Gamepad");
            try
            {
                InputSystem.QueueStateEvent(other, new GamepadState(GamepadButton.South));
                yield return null;
                yield return null;
                Assert.AreSame(card, Interaction.Held);

                InputSystem.RemoveDevice(m_Gamepad);
                yield return null;
                yield return null;
                Assert.IsNull(Interaction.Held);
            }
            finally
            {
                InputSystem.RemoveDevice(other);
            }
        }

        [UnityTest]
        public IEnumerator SpentAbility_CameraDoesNotFollowIt()
        {
            yield return Step(Vector2.right);
            if (Interaction.Hovered == Slots.Expedition.Hero)
                yield return Step(Vector2.down);

            var card = Interaction.Hovered;
            Assert.AreSame(Slots.Expedition.Hand, Slots.GetSlot(card), "the stick changes the selection");
            Assert.IsTrue(Flow.Session.Get<VariableCatalog>().TryGet("charges", out VariableDeclaration charges));
            card.Variables.Set(charges, 1);

            yield return Click(GamepadButton.South);
            yield return LeadTo(GetNearestTarget(card));
            yield return Click(GamepadButton.South);
            yield return WaitUntil(() => Expedition.CanAct);
            yield return null;

            Assert.AreNotSame(Slots.Expedition.Hand, Slots.GetSlot(card));
            Assert.IsFalse(Flow.Location.Get<GamepadCursor>().IsFollowed);
        }

        [UnityTest]
        public IEnumerator Mouse_TakesOver_AndBack()
        {
            yield return Step(Vector2.right);
            var card = Interaction.Hovered;
            Assert.IsNotNull(card);
            yield return null;
            Assert.AreSame(card, Interaction.Hovered, "a resting mouse does not interfere");

            yield return SendMouse(new MouseState { position = new Vector2(5f, Screen.height * 0.5f) });
            Assert.IsNull(Interaction.Hovered);

            yield return Step(Vector2.right);
            Assert.AreSame(card, Interaction.Hovered, "the selection is kept");
        }

        [UnityTest]
        public IEnumerator Inspect_OpensAndCloses()
        {
            yield return Step(Vector2.right);
            var card = Interaction.Hovered;

            yield return Click(GamepadButton.North);
            Assert.AreSame(card, Inspection.Card);

            yield return Send(new GamepadState { rightStick = Vector2.right });
            Assert.AreNotEqual(Quaternion.identity, Presenter.FindCard(card).Tilt.localRotation);

            yield return Click(GamepadButton.East);
            Assert.IsNull(Inspection.Card);
            yield return null;
            Assert.AreSame(card, Interaction.Hovered, "the selection is kept");
        }

        [UnityTest]
        public IEnumerator SkipTurn()
        {
            var turn = Expedition.TurnNumber;

            yield return Click(GamepadButton.West);
            yield return WaitUntil(() => Expedition.CanAct);

            Assert.AreEqual(turn + 1, Expedition.TurnNumber);
        }

        private IEnumerator Take()
        {
            yield return Step(Vector2.right);
            Assert.IsNotNull(Interaction.Hovered);

            var card = Interaction.Hovered;
            yield return Click(GamepadButton.South);
            Assert.AreSame(card, Interaction.Held);
        }

        private Slot GetNearestTarget(Entity card)
        {
            return Expedition.GetAllowedMoves(card)
                .OrderBy(slot => Vector2.Distance(GetScreenPoint(slot), GetCursor()))
                .First();
        }

        // Правый стик ведет карту; у края экрана поле движется вместе с камерой
        private IEnumerator LeadTo(Slot slot)
        {
            yield return WaitUntil(() => TickLead(slot));
            yield return null;
        }

        // true - карта у цели, стик отпущен
        private bool TickLead(Slot slot)
        {
            var accuracy = Screen.height * 0.03f;
            var offset = GetScreenPoint(slot) - GetCursor();
            bool isReached = offset.magnitude <= accuracy;

            // У цели медленнее: за кадр карта не должна ее проскочить
            var speed = Mathf.Clamp(offset.magnitude / (Screen.height * 0.2f), 0.25f, 0.7f);
            var stick = isReached ? Vector2.zero : offset.normalized * speed;
            InputSystem.QueueStateEvent(m_Gamepad, new GamepadState { rightStick = stick });
            return isReached;
        }

        private Vector2 GetCursor()
        {
            return Flow.Location.Get<GamepadCursor>().Position.GetValueOrDefault();
        }

        private Vector2 GetScreenPoint(Slot slot)
        {
            var camera = Object.FindFirstObjectByType<LocationCamera>().Camera;
            return camera.WorldToScreenPoint(Presenter.FindSlot(slot.Id).transform.position);
        }

        private IEnumerator Step(Vector2 direction)
        {
            yield return Send(new GamepadState { leftStick = direction });
            yield return Send(new GamepadState());
        }

        private IEnumerator Click(GamepadButton button)
        {
            yield return Send(new GamepadState(button));
            yield return Send(new GamepadState());
        }

        private IEnumerator SendMouse(MouseState state)
        {
            InputSystem.QueueStateEvent(m_Mouse, state);
            yield return null;
            yield return null;
        }

        // Событие обрабатывается в начале следующего кадра
        private IEnumerator Send(GamepadState state)
        {
            InputSystem.QueueStateEvent(m_Gamepad, state);
            yield return null;
            yield return null;
        }
    }
}
