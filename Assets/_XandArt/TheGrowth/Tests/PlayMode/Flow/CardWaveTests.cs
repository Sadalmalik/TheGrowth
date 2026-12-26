using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    // Волна Cards.RevealAround вокруг героя и прерванный переворот карты в настоящей сцене экспедиции
    public sealed class CardWaveTests : ExpeditionSceneFixture
    {
        private const int LongEnough = 60;
        private const float Frame = 0.01f;

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
        }

        // Ошибка в логе роняет тест сама
        [UnityTest]
        public IEnumerator LocationClosedDuringWave_Stops()
        {
            yield return EnterExpedition();
            var expedition = Flow.Session.Get<ExpeditionSystem>();
            var cards = Flow.Session.Get<CardSystem>();
            var pool = Flow.Location.Get<CardViewPool>();
            var hero = Slots.Expedition.Hero;

            // Открыты волной при раздаче; выход открывает себя сам
            var closed = Slots.Expedition.Field.Cells
                .Where(cell => !cell.HasTag("Exit"))
                .SelectMany(cell => cell.Entities)
                .Where(card => card != hero && card.Get<CardBrain>() is { IsFaceUp: true })
                .ToArray();
            Assert.That(expedition.GetTakeableCards(), Does.Contain(hero));
            var opened = new List<Entity>();
            foreach (var card in closed)
            {
                var brain = card.GetRequired<CardBrain>();
                brain.SetFaceUp(false);
                brain.FaceChanged += _ => opened.Add(card);
            }

            cards.InvokeHook(hero, CardHooks.OnPlacedFirstTime).Forget();
            Assert.AreEqual(1, opened.Count);
            Assert.That(expedition.GetTakeableCards(), Is.Empty, "the hero can't be taken during the wave");
            yield return WaitUntil(() => opened.Count == 2);

            Flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.MainMenu, IsTransitioning: false });
            for (var i = 0; i < LongEnough; i++)
                yield return null;

            Assert.Less(opened.Count, closed.Length, "the rest of the wave is canceled");
            Assert.AreEqual(0, pool.CountActive);
        }

        // Герой встает среди закрытых карт: ход ждет волну, хотя Teleport уже возвращается в руку
        [UnityTest]
        public IEnumerator Teleport_ClosedCardsAround_TurnEnds()
        {
            yield return EnterExpedition();
            var expedition = Flow.Session.Get<ExpeditionSystem>();
            var teleport = Slots.Expedition.Hand.Entities.Single(card => card.Model.Id == "Teleport");
            var target = expedition.GetAllowedMoves(teleport).OrderByDescending(CountClosedAround).First();
            Assert.Greater(CountClosedAround(target), 0);
            var turn = expedition.TurnNumber;

            var play = expedition.Play(teleport, target).Preserve();
            yield return WaitUntil(() => play.Status != UniTaskStatus.Pending);

            Assert.AreSame(target, Slots.GetSlot(Slots.Expedition.Hero));
            Assert.AreEqual(turn + 1, expedition.TurnNumber);
        }

        [UnityTest]
        public IEnumerator FlippedBackHalfway_ShownRight()
        {
            yield return EnterExpedition();
            var card = GetFieldCard();
            var view = Presenter.FindCard(card);
            var brain = card.GetRequired<CardBrain>();
            bool isFaceUp = brain.IsFaceUp;
            yield return FlipHalfway(card);
            var wait = view.WaitIdle().Preserve();

            brain.SetFaceUp(isFaceUp);
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status);
            yield return WaitUntil(() => wait.Status == UniTaskStatus.Succeeded);

            Assert.Less(GetAngle(view, isFaceUp), 0.1f);
        }

        // Ошибка в логе роняет тест сама
        [UnityTest]
        public IEnumerator DestroyedHalfway_ViewReleased()
        {
            yield return EnterExpedition();
            var card = GetFieldCard();
            var view = Presenter.FindCard(card);
            yield return FlipHalfway(card);
            var wait = view.WaitIdle().Preserve();
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status);

            Flow.Session.Get<EntityRegistry>().Destroy(card);
            yield return WaitUntil(() => view.Entity == null);
            yield return WaitUntil(() => wait.Status == UniTaskStatus.Succeeded);

            Assert.IsFalse(view.gameObject.activeSelf);
        }

        // Закрытые карты в соседних клетках, шаг сетки поля - 2.1 x 2.8 м
        private int CountClosedAround(Slot slot)
        {
            var center = Presenter.FindSlot(slot.Id).transform.position;
            return Slots.Expedition.Field.Cells.Count(cell =>
            {
                var offset = Presenter.FindSlot(cell.Id).transform.position - center;
                return cell != slot
                    && Mathf.Abs(offset.x) < 3f
                    && Mathf.Abs(offset.z) < 4f
                    && cell.Entities.Any(card => card.Get<CardBrain>() is { IsFaceUp: false });
            });
        }

        private Entity GetFieldCard()
        {
            return Slots.Expedition.Field.Cells
                .Where(cell => cell.Count == 1)
                .Select(cell => cell.Entities[0])
                .First(card => card != Slots.Expedition.Hero);
        }

        // Кадр - ровно Frame секунд: середину переворота не пропустить
        private IEnumerator FlipHalfway(Entity card)
        {
            Time.captureDeltaTime = Frame;
            var view = Presenter.FindCard(card);
            var brain = card.GetRequired<CardBrain>();
            bool isFaceUp = brain.IsFaceUp;
            brain.SetFaceUp(!isFaceUp);
            yield return WaitUntil(() => GetAngle(view, isFaceUp) > 45f);

            Assert.Greater(GetAngle(view, !isFaceUp), 10f, "still turning");
        }

        // Угол в градусах до нужной стороны
        private static float GetAngle(CardView view, bool isFaceUp)
        {
            return Quaternion.Angle(CardView.GetFlipRotation(isFaceUp), view.Flip.localRotation);
        }
    }
}
