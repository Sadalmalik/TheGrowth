using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Heroes;
using TheGrowth.Presentation.Slots;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Столбцы карт инвентаря (<see cref="LoadoutFilter"/>) во второй области настоящей сцены хаба: карты вылетают из стопки при
    /// входе и возвращаются при выходе, загрузка в этой области, выход в меню во время перелёта.
    /// </summary>
    public sealed class SlotFilterTransitionTests : ExpeditionStartFixture
    {
        private void AssertInColumns()
        {
            foreach (var card in Slots.Inventory.Entities)
            {
                bool isHero = HeroRules.CanBeHero(card.Model, out _);
                bool isAbility = HeroRules.CanBeInHand(card.Model, Loadout.Hero.Model, out _);
                var expected = isHero
                    ? Heroes
                    : isAbility
                        ? Abilities
                        : Stack;
                Assert.AreSame(expected, Presenter.FindSlot(card), card.ToString());
                Assert.AreSame(expected.transform, Presenter.FindCard(card).transform.parent);
            }

            Assert.AreSame(Loadout.Hero, Presenter.GetCards(Heroes).Last());
            Assert.AreSame(Loadout.Abilities.Last(), Presenter.GetCards(Abilities).Last());
        }

        [UnityTest]
        public IEnumerator EnterAndLeave_CardsFlyFromStackAndBack()
        {
            var room = Areas.Current.Id;
            yield return WaitForCards();

            EnterArea(StartId);
            Assert.AreEqual(Slots.Inventory.Count, Presenter.GetCards(Stack).Count, "the camera is still in the room");
            yield return WaitUntil(() => Areas.Active != null);
            AssertInColumns();
            Assert.IsFalse(IsInPlace(Loadout.Hero), "the card flies");
            yield return WaitForArea(StartId);
            yield return WaitForCards();

            EnterArea(room);
            Assert.AreEqual(StartId, Areas.Current.Id, "the camera is still here");
            Assert.That(Presenter.GetCards(Stack), Is.EqualTo(Slots.Inventory.Entities));
            Assert.IsFalse(IsInPlace(Loadout.Hero));
            yield return WaitForArea(room);
            yield return WaitForCards();
        }

        [UnityTest]
        public IEnumerator PickAbility_LowestCardMovesAtOnce()
        {
            yield return EnterStart();
            var card = Presenter.GetCards(Abilities).First();

            Loadout.PickAbility(card);

            Assert.AreSame(card, Presenter.GetCards(Abilities).Last());
            Assert.IsTrue(Presenter.FindCard(card).IsMoving);
            yield return WaitForCards();
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_InArea_CardsInColumnsAtOnce()
        {
            EnterArea(StartId);
            yield return WaitForArea(StartId);
            var save = SaveGameRequest.Manual();
            yield return Flow.Request(save).ToCoroutine();
            var session = Flow.Session;

            Flow.Request(new LoadGameRequest(save.Saved.SlotId)).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.Hub, Location: { } } && Flow.Session != session);

            AssertInColumns();
            Assert.IsTrue(Slots.Inventory.Entities.All(IsInPlace));
            yield return WaitUntil(() => !Flow.IsTransitioning);
        }

        [UnityTest]
        public IEnumerator ExitToMenu_WhileCardsFly()
        {
            EnterArea(StartId);
            yield return WaitUntil(() => Areas.Active != null);
            Assert.IsFalse(IsInPlace(Loadout.Hero));

            yield return Flow.Request(new ExitToMenuRequest()).ToCoroutine();

            Assert.AreEqual(FlowState.MainMenu, Flow.State);
        }
    }
}
