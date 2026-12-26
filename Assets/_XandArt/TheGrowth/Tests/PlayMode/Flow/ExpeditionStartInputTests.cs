using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Flow;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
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

        // Только в своем тесте
        private Touchscreen m_Screen;

        private Entity m_Ability;

        private CardInteraction Interaction => Flow.Location.Get<CardInteraction>();
        private CardInspector Inspector => Flow.Location.Get<CardInspector>();
        private bool IsPicked => Loadout.Abilities.Last() == m_Ability;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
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
            if (m_Screen != null)
                InputSystem.RemoveDevice(m_Screen);

            m_Screen = null;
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
            Assert.IsNotEmpty(DeckCards);
            Assert.IsTrue(DeckCards.All(view => view.IsMoving), "the cards fly out of the location");
            yield return WaitUntil(() => DeckCards.All(view => !view.IsMoving));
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
            yield return Send(Mouse, new MouseState { position = card }.WithButton(MouseButton.Right));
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
            AddGamepad();
            Flow.Location.Get<GamepadCursor>().MoveTo(GetScreenPoint(m_Ability));
            yield return Step(Vector2.right);
            Assert.AreSame(m_Ability, Interaction.Hovered, "the nearest is first");

            yield return PressButton(GamepadButton.South);
            Assert.IsTrue(IsPicked);
            Assert.IsNull(Interaction.Held);
            Assert.AreSame(m_Ability, Interaction.Hovered, "the selection is kept");

            yield return Send(Gamepad, new GamepadState(GamepadButton.North));
            Assert.IsTrue(Inspector.IsOpen);
            yield return Send(Gamepad, new GamepadState());
            yield return PressButton(GamepadButton.North);
            Assert.IsFalse(Inspector.IsOpen);
            yield return WaitForCards();
        }

        [UnityTest]
        public IEnumerator Gamepad_LocationPlace()
        {
            AddGamepad();
            Flow.Location.Get<GamepadCursor>().MoveTo(GetScreenPoint(Place.transform.position));
            yield return Step(Vector2.right);
            Assert.AreSame(Place, Objects.Hovered);

            yield return PressButton(GamepadButton.South);
            Assert.AreSame(Place.Location, Loadout.Location);
        }

        // Прежние карты долетают к своему месту и освобождаются, выход в меню - во время перелета
        [UnityTest]
        public IEnumerator Deck_QuickChange_ViewsReturnToPool()
        {
            var pool = Flow.Location.Get<CardViewPool>();
            var count = pool.CountActive;
            Loadout.SetLocation(Place.Location);
            var shown = DeckCards.Count();
            yield return null;
            Loadout.SetLocation(null);
            yield return null;
            Loadout.SetLocation(Place.Location);
            Assert.AreEqual(shown, DeckCards.Count());
            Assert.AreEqual(count + shown * 2, pool.CountActive);

            yield return WaitUntil(() => pool.CountActive == count + shown);
            yield return WaitUntil(() => DeckCards.All(view => !view.IsMoving));

            Loadout.SetLocation(null);
            yield return Flow.Request(new ExitToMenuRequest()).ToCoroutine();
            Assert.AreEqual(FlowState.MainMenu, Flow.State);
            Assert.AreEqual(0, pool.CountActive);
        }

        private IEnumerator Touch(TouchPhase phase, Vector2 position)
        {
            return Send(m_Screen, new TouchState { touchId = 1, phase = phase, position = position });
        }
    }
}
