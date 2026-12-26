using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Flow;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Мышь, касание и геймпад на экране старта экспедиции: клик по карте столбца и по месту локации, осмотр карты, когда
    /// клики не принимаются.
    /// </summary>
    public sealed class ExpeditionStartInputTests : ExpeditionStartFixture
    {
        // Дольше долгого касания
        private const float LongPress = 0.6f;

        private Mouse m_Mouse;

        // Только в своих тестах
        private Touchscreen m_Screen;
        private Gamepad m_Gamepad;

        private Entity m_Ability;

        private CardInteraction Interaction => Flow.Location.Get<CardInteraction>();
        private SceneObjectInteraction Objects => Flow.Location.Get<SceneObjectInteraction>();
        private CardInspector Inspector => Flow.Location.Get<CardInspector>();
        private bool IsPicked => Loadout.Abilities.Last() == m_Ability;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            yield return EnterStart();
            m_Ability = Presenter.GetCards(Abilities).First();
            Assert.IsFalse(IsPicked);

            var camera = Areas.Camera.Camera;
            var ray = camera.ScreenPointToRay(GetScreenPoint(m_Ability));
            Assert.AreSame(m_Ability, new PointerRaycaster().Find(ray, camera.farClipPlane).Card, "nothing is over the card");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var device in new InputDevice[] { m_Mouse, m_Screen, m_Gamepad })
            {
                if (device != null)
                    InputSystem.RemoveDevice(device);
            }

            m_Screen = null;
            m_Gamepad = null;
        }

        [UnityTest]
        public IEnumerator Mouse_ClickOnRelease_CardAndLocation()
        {
            var card = GetScreenPoint(m_Ability);
            yield return Point(card);
            Assert.AreSame(m_Ability, Interaction.Hovered);

            yield return Press(card);
            Assert.IsNull(Interaction.Held, "the card can't be taken");
            Assert.IsFalse(IsPicked, "the button is still down");

            yield return Point(card);
            Assert.IsTrue(IsPicked);

            var place = GetScreenPoint(Place.transform.position);
            yield return Press(place);
            Assert.AreSame(Place, Objects.Hovered);
            yield return Point(place);
            Assert.AreSame(Place.Location, Loadout.Location);
            Assert.IsNotEmpty(Deck.Cards);
            Assert.IsTrue(Deck.Cards.All(view => view.IsMoving), "the cards fly out of the location");
            yield return WaitUntil(() => Deck.Cards.All(view => !view.IsMoving));
        }

        [UnityTest]
        public IEnumerator Mouse_ShiftOrOtherTarget_NotClick()
        {
            var card = GetScreenPoint(m_Ability);
            yield return Press(card);
            yield return Press(card + Vector2.up * (Screen.height * 0.05f));
            yield return Point(card);
            Assert.IsFalse(IsPicked, "shifted");

            yield return Press(GetScreenPoint(Place.transform.position));
            yield return Point(card);
            Assert.IsFalse(IsPicked, "pressed on another target");
            Assert.IsNull(Loadout.Location);
        }

        [UnityTest]
        public IEnumerator Mouse_ScriptOrInputBlocked_NotClick()
        {
            var card = GetScreenPoint(m_Ability);
            var place = GetScreenPoint(Place.transform.position);
            var gate = new UniTaskCompletionSource();
            Flow.Session.Scripts.RunCode("test", _ => gate.Task).Forget();
            yield return ClickBoth();
            gate.TrySetResult();

            using (Flow.Location.Get<InputService>().Block(this))
                yield return ClickBoth();

            Assert.IsFalse(IsPicked);
            Assert.IsNull(Loadout.Location);

            IEnumerator ClickBoth()
            {
                yield return Press(card);
                yield return Point(card);
                yield return Press(place);
                yield return Point(place);
            }
        }

        // Клик во время осмотра только закрывает его
        [UnityTest]
        public IEnumerator Mouse_RightButton_InspectsCard()
        {
            var card = GetScreenPoint(m_Ability);
            yield return Send(m_Mouse, new MouseState { position = card }.WithButton(MouseButton.Right));
            Assert.IsTrue(Inspector.IsOpen);
            yield return Point(card);

            yield return Press(card);
            yield return Point(card);

            Assert.IsFalse(Inspector.IsOpen);
            Assert.IsFalse(IsPicked);
            yield return WaitForCards();
        }

        [UnityTest]
        public IEnumerator Touch_TapPicks_LongPressInspects()
        {
            m_Screen = InputSystem.AddDevice<Touchscreen>("Test Screen");
            var card = GetScreenPoint(m_Ability);
            yield return Touch(TouchPhase.Began, card);
            yield return new WaitForSecondsRealtime(LongPress);
            Assert.IsTrue(Inspector.IsOpen);
            yield return Touch(TouchPhase.Ended, card);
            Assert.IsFalse(IsPicked);

            yield return Touch(TouchPhase.Began, card);
            yield return Touch(TouchPhase.Ended, card);
            Assert.IsFalse(Inspector.IsOpen);
            yield return WaitForCards();

            yield return Touch(TouchPhase.Began, card);
            yield return Touch(TouchPhase.Ended, card);
            Assert.IsTrue(IsPicked);

            var place = GetScreenPoint(Place.transform.position);
            yield return Touch(TouchPhase.Began, place);
            yield return Touch(TouchPhase.Ended, place);
            Assert.AreSame(Place.Location, Loadout.Location);
        }

        [UnityTest]
        public IEnumerator Gamepad_CardOfColumn()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            Flow.Location.Get<GamepadCursor>().MoveTo(GetScreenPoint(m_Ability));
            yield return Step(Vector2.right);
            Assert.AreSame(m_Ability, Interaction.Hovered, "the nearest is first");

            yield return Send(m_Gamepad, new GamepadState(GamepadButton.South));
            yield return Send(m_Gamepad, new GamepadState());
            Assert.IsTrue(IsPicked);
            Assert.IsNull(Interaction.Held);
            Assert.AreSame(m_Ability, Interaction.Hovered, "the selection is kept");

            yield return Send(m_Gamepad, new GamepadState(GamepadButton.North));
            Assert.IsTrue(Inspector.IsOpen);
            yield return Send(m_Gamepad, new GamepadState());
            yield return Send(m_Gamepad, new GamepadState(GamepadButton.North));
            yield return Send(m_Gamepad, new GamepadState());
            Assert.IsFalse(Inspector.IsOpen);
            yield return WaitForCards();
        }

        [UnityTest]
        public IEnumerator Gamepad_LocationPlace()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>("Test Gamepad");
            Flow.Location.Get<GamepadCursor>().MoveTo(GetScreenPoint(Place.transform.position));
            yield return Step(Vector2.right);
            Assert.AreSame(Place, Objects.Hovered);

            yield return Send(m_Gamepad, new GamepadState(GamepadButton.South));
            yield return Send(m_Gamepad, new GamepadState());
            Assert.AreSame(Place.Location, Loadout.Location);
        }

        // Прежние карты долетают к своему месту и освобождаются, выход в меню - во время перелета
        [UnityTest]
        public IEnumerator Deck_QuickChange_ViewsReturnToPool()
        {
            var pool = Flow.Location.Get<CardViewPool>();
            var count = pool.CountActive;
            Loadout.SetLocation(Place.Location);
            var shown = Deck.Cards.Count;
            yield return null;
            Loadout.SetLocation(null);
            yield return null;
            Loadout.SetLocation(Place.Location);
            Assert.AreEqual(shown, Deck.Cards.Count);
            Assert.AreEqual(count + shown * 2, pool.CountActive);

            yield return WaitUntil(() => pool.CountActive == count + shown);
            yield return WaitUntil(() => Deck.Cards.All(view => !view.IsMoving));

            Loadout.SetLocation(null);
            yield return Flow.Request(new ExitToMenuRequest()).ToCoroutine();
            Assert.AreEqual(FlowState.MainMenu, Flow.State);
            Assert.AreEqual(0, pool.CountActive);
        }

        private Vector2 GetScreenPoint(Entity card)
        {
            return GetScreenPoint(Presenter.FindCard(card).transform.position);
        }

        private Vector2 GetScreenPoint(Vector3 position)
        {
            return Areas.Camera.Camera.WorldToScreenPoint(position);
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
