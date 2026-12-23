using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Decks;
using TheGrowth.UI.Loading;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    // Анимации карт в настоящей сцене экспедиции: раздача на глазах у игрока, ожидание перемещения и исчезновения
    public sealed class CardAnimationPlayTests : ExpeditionSceneFixture
    {
        [UnityTest]
        public IEnumerator Deal_OneByOne_WithoutLoadingScreen()
        {
            yield return BeginExpedition();
            yield return WaitUntil(() => CountOnField() > 0);

            var first = CountOnField();
            Assert.IsTrue(Flow.IsTransitioning);
            Assert.IsFalse(Flow.Session.Get<ILoadingScreen>().IsVisible);
            Assert.Greater(Slots.Expedition.Deck.Count, 1);
            yield return WaitUntil(() => CountOnField() > first);

            yield return WaitUntil(() => !Flow.IsTransitioning);
            Assert.IsTrue(
                Slots.Expedition.Field.Cells.All(cell => !cell.IsEmpty || cell.HasTag(DealSystem.PlayerSpawnTag)),
                "free cells are taken by the filler card of the deck");
            foreach (var card in Slots.Expedition.Field.Cells.SelectMany(cell => cell.Entities))
                Assert.Less(Presenter.FindCard(card).transform.localPosition.magnitude, 0.1f, $"{card} is on its place");
        }

        [UnityTest]
        public IEnumerator MoveAndDestroy_ScriptWaitsForView()
        {
            yield return EnterExpedition();
            var cards = Flow.Session.Get<CardSystem>();
            var heroCell = Slots.GetSlot(Slots.Expedition.Hero);
            var cells = Slots.Expedition.Field.Cells.Where(cell => cell != heroCell).ToArray();
            var from = cells.First(cell => !cell.IsEmpty);
            var card = from.Entities[0];
            var target = cells.First(cell => cell != from);

            var move = cards.MoveWithoutHooks(card, target).Preserve();
            Assert.AreSame(target, Slots.GetSlot(card));
            Assert.AreEqual(UniTaskStatus.Pending, move.Status);
            yield return WaitUntil(() => move.Status == UniTaskStatus.Succeeded);
            Assert.Less(Presenter.FindCard(card).transform.localPosition.magnitude, 0.1f);

            var view = Presenter.FindCard(card);
            var destroy = cards.Destroy(card).Preserve();
            Assert.IsNull(Presenter.FindCard(card));
            Assert.AreSame(card, view.Entity, "the view disappears after the entity");
            yield return WaitUntil(() => destroy.Status == UniTaskStatus.Succeeded);
            Assert.IsNull(view.Entity);
            Assert.IsFalse(view.gameObject.activeSelf);
        }

        private int CountOnField()
        {
            return Slots.Expedition?.Field.Cells.Sum(cell => cell.Count) ?? 0;
        }
    }
}
