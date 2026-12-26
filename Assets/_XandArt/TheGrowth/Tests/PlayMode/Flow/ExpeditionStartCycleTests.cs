using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Game.Bootstrap;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Expeditions;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.UI.Root;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Путь игрока через экран старта экспедиции, настоящими устройствами ввода: стол в комнате, выбор, кнопка начала,
    /// экспедиция, возврат в хаб; выход с экрана отменой, сохранение на нём.
    /// </summary>
    public sealed class ExpeditionStartCycleTests : ExpeditionStartFixture
    {
        private const string TableId = "TestTable";

        // Только в своих тестах
        private Keyboard m_Keyboard;

        private bool IsPaused => Object.FindFirstObjectByType<GameStarter>().Global.Get<UIRootViewModel>().Pause.Value != null;
        private Vector2 ButtonPoint => GetScreenPoint(Button.transform.position);

        [TearDown]
        public void TearDown()
        {
            if (m_Keyboard != null)
                InputSystem.RemoveDevice(m_Keyboard);

            m_Keyboard = null;
        }

        [UnityTest]
        public IEnumerator Mouse_TableToExpedition_DefeatReturnsToHub()
        {
            var room = Areas.Current.Id;
            yield return ClickTable();
            Assert.IsNull(Loadout.Location);
            yield return Click(ButtonPoint);
            Assert.AreEqual(FlowState.Hub, Flow.State, "no location is selected");

            var hero = Presenter.GetCards(Heroes).First();
            yield return Click(GetScreenPoint(hero));
            Assert.AreSame(hero, Loadout.Hero);
            yield return WaitForCards();

            var ability = Presenter.GetCards(Abilities).First();
            yield return Click(GetScreenPoint(ability));
            Assert.AreSame(ability, Loadout.Abilities.Last());

            var location = Place.Location;
            yield return Click(GetScreenPoint(Place.transform.position));
            Assert.AreSame(location, Loadout.Location);

            yield return Click(ButtonPoint);
            yield return WaitForExpedition(location);
            Assert.AreSame(hero, Slots.Expedition.Hero);
            CollectionAssert.Contains(Slots.Expedition.Hand.Entities, ability);

            yield return Lose();
            Flow.Request(new LeaveExpeditionRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, IsTransitioning: false, CanSave: true });
            Assert.AreEqual(room, Areas.Current.Id);

            yield return ClickTable();
            Assert.AreSame(hero, Loadout.Hero, "the selection is kept");
            Assert.AreSame(location, Loadout.Location);
            Assert.IsFalse(Button.GetComponent<SceneObjectView>().IsLocked, "can start again at once");

            var other = Find<LocationPlace>().Last(place => place.IsInteractive);
            var otherLocation = other.Location;
            yield return Click(GetScreenPoint(other.transform.position));
            yield return Click(ButtonPoint);
            yield return WaitForExpedition(otherLocation);
        }

        // Локация выгружается внутри Update ввода
        [UnityTest]
        public IEnumerator Gamepad_Start()
        {
            AddGamepad();
            yield return EnterStart();
            Loadout.SetLocation(Place.Location);
            Flow.Location.Get<GamepadCursor>().MoveTo(ButtonPoint);
            yield return Step(Vector2.right);
            Assert.AreSame(Button.GetComponent<SceneObjectView>(), Objects.Hovered);

            yield return PressButton(GamepadButton.South);

            yield return WaitForExpedition(Loadout.Location);
        }

        [UnityTest]
        public IEnumerator Escape_LeavesScreen_ThenPause()
        {
            m_Keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            var room = Areas.Current.Id;
            yield return EnterStart();

            yield return PressEscape();
            Assert.IsFalse(IsPaused);
            yield return WaitForArea(room);

            yield return PressEscape();
            Assert.IsTrue(IsPaused);
        }

        [UnityTest]
        public IEnumerator GamepadEast_LeavesScreen_InRoomDoesNothing()
        {
            AddGamepad();
            var room = Areas.Current.Id;
            yield return EnterStart();

            yield return PressButton(GamepadButton.East);
            yield return WaitForArea(room);
            yield return PressButton(GamepadButton.East);

            Assert.IsFalse(IsPaused, "the pause is on Start");
            Assert.AreEqual(room, Areas.Current.Id);
            yield return PressButton(GamepadButton.Start);
            Assert.IsTrue(IsPaused);
        }

        [UnityTest]
        public IEnumerator Exit_Clicked_ReturnsToRoom()
        {
            var room = Areas.Current.Id;
            yield return EnterStart();
            var exit = Areas.Current.Exit;

            yield return Click(GetScreenPoint(exit.transform.position));

            yield return WaitForArea(room);
        }

        [UnityTest]
        public IEnumerator SaveOnScreen_Load_CanStart()
        {
            yield return EnterStart();
            Loadout.SetLocation(Place.Location);
            var location = Loadout.Location;
            var save = SaveGameRequest.Manual();
            yield return Flow.Request(save).ToCoroutine();
            var session = Flow.Session;

            Flow.Request(new LoadGameRequest(save.Saved.SlotId)).Forget();
            yield return WaitUntil(
                () => Flow is { State: FlowState.Hub, IsTransitioning: false, CanSave: true } && Flow.Session != session);

            Assert.AreEqual(StartId, Areas.Current.Id);
            Assert.AreSame(location, Loadout.Location);
            Assert.IsNotEmpty(DeckCards);
            Assert.IsTrue(DeckCards.All(view => !view.IsMoving));

            yield return Click(ButtonPoint);
            yield return WaitForExpedition(location);
        }

#region Helpers

        // Объект стола - коллайдер; справа его закрывает колода, поэтому нажатие вверху слева
        private IEnumerator ClickTable()
        {
            var table = Find<SceneObjectView>().Single(view => view.Model.Id == TableId);
            Assert.IsTrue(table.TryGetBounds(out Bounds bounds));
            var offset = new Vector3(-bounds.extents.x, bounds.extents.y, 0f) * 0.5f;
            yield return Click(GetScreenPoint(bounds.center + offset));
            yield return WaitForArea(StartId);
            yield return WaitForCards();
        }

        private IEnumerator WaitForExpedition(LocationModel location)
        {
            Time.timeScale = DealTimeScale;
            yield return WaitUntil(() => Flow is { State: FlowState.Expedition, IsTransitioning: false, CanSave: true });
            Time.timeScale = 1f;
            var expedition = Flow.Session.Get<ExpeditionSystem>();
            Assert.IsTrue(expedition.IsActive);
            Assert.AreSame(location, expedition.Location);
        }

        // Ходы кончились - поражение
        private IEnumerator Lose()
        {
            var expedition = Flow.Session.Get<ExpeditionSystem>();
            expedition.SetTurnsLeft(1);
            yield return expedition.SkipTurn().ToCoroutine();
            Assert.IsFalse(expedition.IsActive);
        }

        private IEnumerator PressEscape()
        {
            yield return Send(m_Keyboard, new KeyboardState(Key.Escape));
            yield return Send(m_Keyboard, new KeyboardState());
        }

#endregion
    }
}
