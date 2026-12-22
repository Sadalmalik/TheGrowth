using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Entities;
using TheGrowth.Tests.EditMode.Scripting;

namespace TheGrowth.Tests.EditMode.Cards
{
    /// <summary>
    /// Ожидание анимаций (<see cref="CardAnimationSystem"/>): модель меняется сразу, хуки - после анимации; раздача - с паузами;
    /// без аниматора всё синхронно; уничтожение сессии прерывает ожидание.
    /// </summary>
    public sealed class CardAnimationTests
    {
        private CardTestKit m_Kit;
        private CardSession m_Cards;
        private FakeAnimator m_Animator;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit(3, 1.5f, 2f);
            m_Kit.Deck(new DeckEntry(m_Kit.Alpha, 2), new DeckEntry(m_Kit.Beta, 1));
        }

        [TearDown]
        public void TearDown()
        {
            m_Cards?.Dispose();
            m_Kit.Dispose();
        }

        private void Open(bool expeditionSlots = true)
        {
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: expeditionSlots));
            m_Animator = new FakeAnimator();
            m_Cards.Session.Get<CardAnimationSystem>().Attach(m_Animator);
        }

        [Test]
        public void Move_HooksAfterAnimation()
        {
            Open();
            var card = m_Cards.Place(m_Kit.Alpha, "b1");

            var move = Probe.Watch(m_Cards.Cards.Move(card, m_Cards.Cell("b2")));

            Assert.AreSame(m_Cards.Cell("b2"), m_Cards.Slots.GetSlot(card), "the model is changed at once");
            Assert.IsEmpty(m_Cards.Trace.Entries);
            Assert.IsFalse(move.IsCompleted);

            m_Animator.Finish();

            Assert.IsTrue(move.IsCompleted);
            Assert.That(m_Cards.Trace.Entries, Is.EqualTo(new[] { "Alpha: OnPlaced" }));
        }

        // Два move в parallel: пока идут анимации, вторая карта уже легла на первую
        [Test]
        public void MovesInParallel_SameHooksAsWithoutAnimator()
        {
            Open();
            m_Cards.Place(m_Kit.Gamma, "b2");
            var first = m_Cards.Place(m_Kit.Alpha, "b1");
            var second = m_Cards.Place(m_Kit.Beta, "b3");

            m_Cards.Cards.Move(first, m_Cards.Cell("b2")).Forget();
            m_Cards.Cards.Move(second, m_Cards.Cell("b2")).Forget();
            m_Animator.Finish();

            Assert.That(
                m_Cards.Trace.Entries,
                Is.EqualTo(
                    new[] { "Gamma: OnCovered <- Alpha", "Alpha: OnPlaced", "Alpha: OnCovered <- Beta", "Beta: OnPlaced" }));
        }

        [Test]
        public void MovedAgainWhileWaiting_PlacedOnlyInLastSlot()
        {
            Open();
            m_Cards.Place(m_Kit.Gamma, "b2");
            var card = m_Cards.Place(m_Kit.Alpha, "b1");

            m_Cards.Cards.Move(card, m_Cards.Cell("b2")).Forget();
            m_Cards.Cards.Move(card, m_Cards.Cell("b3")).Forget();
            m_Animator.Finish();

            Assert.That(m_Cards.Trace.Entries, Is.EqualTo(new[] { "Gamma: OnUnCovered <- Alpha", "Alpha: OnPlaced" }));
        }

        [Test]
        public void Flip_HookAfterAnimation()
        {
            Open();
            var card = m_Cards.Place(m_Kit.Alpha, "b1");

            m_Cards.Cards.Flip(card).Forget();
            Assert.IsFalse(card.GetRequired<CardBrain>().IsFaceUp);
            Assert.IsEmpty(m_Cards.Trace.Entries);

            m_Animator.Finish();
            Assert.That(m_Cards.Trace.Entries, Is.EqualTo(new[] { "Alpha: OnFlipped" }));
        }

        [Test]
        public void CreateAndDestroy_WaitForAnimation()
        {
            Open();
            var create = m_Cards.Cards.Create(m_Kit.Alpha, m_Cards.Cell("b1")).Preserve();
            Assert.IsEmpty(m_Cards.Trace.Entries);
            m_Animator.Finish();
            var card = create.GetAwaiter().GetResult();

            var destroy = Probe.Watch(m_Cards.Cards.Destroy(card));
            Assert.IsFalse(m_Cards.Entities.Contains(card));
            Assert.IsFalse(destroy.IsCompleted);
            m_Animator.Finish();
            Assert.IsTrue(destroy.IsCompleted);
        }

        [Test]
        public void Deal_OneByOne_HooksAfterAllCards()
        {
            Open(expeditionSlots: false);
            var hero = m_Cards.Slots.Create(m_Kit.Hero, m_Cards.Slots.Inventory);
            var start = Probe.Watch(m_Cards.Expedition.Start(m_Kit.Location, hero));

            Assert.AreEqual(1, CountOnField());
            m_Animator.Finish();
            Assert.AreEqual(2, CountOnField());
            Assert.IsEmpty(m_Cards.Trace.Entries);
            for (var i = 0; i < 10 && !start.IsCompleted; i++)
                m_Animator.Finish();

            Assert.IsTrue(start.IsCompleted);
            Assert.AreEqual(4, CountOnField(), "three cards and the hero");
        }

        [Test]
        public void SessionDisposed_WhileWaiting_NoHooks()
        {
            Open();
            var card = m_Cards.Place(m_Kit.Alpha, "b1");
            var move = Probe.Watch(m_Cards.Cards.Move(card, m_Cards.Cell("b2")));
            var trace = m_Cards.Trace;

            m_Cards.Dispose();
            m_Cards = null;
            m_Animator.Finish();

            Assert.IsInstanceOf<OperationCanceledException>(move.Exception);
            Assert.IsEmpty(trace.Entries);
        }

        private int CountOnField()
        {
            return m_Cards.Slots.Expedition.Field.Cells.Sum(cell => cell.Count);
        }

        // Ждет Finish: завершает все текущие ожидания
        private sealed class FakeAnimator : ICardAnimator
        {
            private readonly List<UniTaskCompletionSource> m_Waiting = new List<UniTaskCompletionSource>();

            public UniTask Wait(Entity entity)
            {
                return WaitDealInterval(entity);
            }

            public UniTask WaitDealInterval(Entity card)
            {
                var source = new UniTaskCompletionSource();
                m_Waiting.Add(source);
                return source.Task;
            }

            public void Finish()
            {
                var waiting = m_Waiting.ToArray();
                m_Waiting.Clear();
                foreach (var source in waiting)
                    source.TrySetResult();
            }
        }
    }
}
