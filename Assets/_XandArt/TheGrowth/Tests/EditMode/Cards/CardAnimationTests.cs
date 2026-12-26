using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Tests.EditMode.Presentation;
using TheGrowth.Tests.EditMode.Scripting;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Cards
{
    /// <summary>
    /// Ожидание анимаций (<see cref="CardAnimationSystem"/>): модель меняется сразу, хуки - после анимации; раздача - с паузами;
    /// без аниматора всё синхронно; уничтожение сессии прерывает ожидание. Скрипты контента: <c>Cards.RevealAround</c>
    /// открывает закрытые карты по одной с паузой; ход и конец экспедиции ждут волну, но не последние перевороты.
    /// <c>background</c> только с анимациями моделей и паузами не держит ни ход, ни ввод, ни точку сохранения.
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
            AttachAnimator();
        }

        private void AttachAnimator()
        {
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
        public void Deal_Fillers_OneByOne()
        {
            m_Kit.Location.Deck.SetFillerCard(m_Kit.Plain);
            Open();
            var hero = m_Cards.Slots.Create(m_Kit.Hero, m_Cards.Slots.Inventory);

            var deal = Probe.Watch(m_Cards.Dealer.Deal(hero));

            for (var count = 1; count <= 9; count++)
            {
                Assert.AreEqual(count, CountOnField());
                Assert.IsEmpty(m_Cards.Trace.Entries);
                m_Animator.Finish();
            }

            for (var i = 0; i < 20 && !deal.IsCompleted; i++)
                m_Animator.Finish();

            Assert.IsTrue(deal.IsCompleted);
            Assert.AreEqual(10, CountOnField(), "nine cells and the hero");
        }

        // Заполнители создаются до первой паузы, чтобы колода не росла на глазах у игрока
        [Test]
        public void Deal_Fillers_DeckNeverGrowsAfterFirstCard()
        {
            var deck = m_Kit.Location.Deck;
            deck.EntryList.Add(new DeckEntry(m_Kit.Exit));
            deck.SetFillerCard(m_Kit.Plain);
            Open();
            var hero = m_Cards.Slots.Create(m_Kit.Hero, m_Cards.Slots.Inventory);

            var deal = Probe.Watch(m_Cards.Dealer.Deal(hero));

            Assert.AreEqual(1, CountOnField(), "the exit is dealt first");
            var left = m_Cards.Slots.Expedition.Deck.Count;
            for (var step = 1; step <= 30 && !deal.IsCompleted; step++)
            {
                m_Animator.Finish();
                var count = m_Cards.Slots.Expedition.Deck.Count;
                Assert.That(count, Is.LessThanOrEqualTo(left), $"the deck grows at step {step}");
                left = count;
            }

            Assert.IsTrue(deal.IsCompleted);
            Assert.AreEqual(0, left);
            Assert.AreEqual(10, CountOnField(), "nine cells and the hero");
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

#region Background flips

        private const float WaveTimeout = 10f;
        private const float LongerThanPause = 0.2f;

        // Карта под активной (b2) - сразу, вместе с первой картой волны
        [UnityTest]
        public IEnumerator RevealAround_OpensOneByOne_DoesNotWaitForFlips()
        {
            Open();
            var closed = new[] { "a1", "b1", "b2", "c3" }
                .Select(cell => m_Cards.Place(m_Kit.Alpha, cell, faceUp: false))
                .ToArray();
            var active = m_Cards.Place(m_Kit.Plain, "b2");
            var opened = RecordOpened(closed);

            var run = RunScript(active, "call Cards.RevealAround", "trace [active card] next");

            // Дальше за кадр - не больше одной карты: пауза после каждой
            var counts = new List<int> { opened.Count };
            var end = Time.realtimeSinceStartup + WaveTimeout;
            while (!run.IsCompleted && Time.realtimeSinceStartup < end)
            {
                yield return null;
                if (opened.Count != counts.Last())
                    counts.Add(opened.Count);
            }

            Assert.IsTrue(run.IsCompleted);
            Assert.That(counts, Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(opened, Is.EqualTo(closed));
            Assert.That(m_Cards.Trace.Entries, Is.EqualTo(new[] { "Plain: next" }), "OnFlipped waits for the flips");
            Assert.IsFalse(m_Cards.Runner.IsIdle, "no save point until the flips end");

            m_Animator.Finish();

            Assert.AreEqual(closed.Length, m_Cards.Trace.Entries.Count(entry => entry.EndsWith("OnFlipped")));
            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
        }

        [Test]
        public void RevealAround_OpenCards_NoPause()
        {
            Open();
            foreach (var cell in new[] { "a1", "a2", "a3", "b1" })
                m_Cards.Place(m_Kit.Alpha, cell);

            var active = m_Cards.Place(m_Kit.Plain, "b2");

            var run = RunScript(active, "call Cards.RevealAround");
            Assert.IsTrue(run.IsCompleted, "nothing to open around");

            var closed = m_Cards.Place(m_Kit.Alpha, "c3", faceUp: false);
            RunScript(active, "call Cards.RevealAround");
            Assert.IsTrue(CardSession.IsFaceUp(closed), "the open cards before it are passed at once");
        }

        // Монстр открывается последним: ход ждет всю волну
        [UnityTest]
        public IEnumerator HeroStep_RevealedMonsterActsInSameTurn()
        {
            var hero = StartExpedition();
            m_Cards.Place(m_Kit.Plain, "a2");
            m_Cards.Place(m_Kit.Plain, "b1", faceUp: false);
            m_Cards.Place(m_Kit.Plain, "b2");
            var monster = m_Cards.Place(m_Kit.Monster, "b3", faceUp: false);

            var play = Play(hero, "a2");
            m_Animator.Finish();

            Assert.IsFalse(play.IsCompleted);
            Assert.IsFalse(CardSession.IsFaceUp(monster), "the monster waits for the pause");
            Assert.AreEqual(1, m_Cards.Expedition.TurnNumber, "the turn waits for the wave");
            Assert.IsFalse(m_Cards.Expedition.CanAct);
            Assert.IsEmpty(m_Cards.Expedition.GetTakeableCards(), "the hero can't be taken during the wave");

            yield return CardSession.WaitComplete(play);

            Assert.IsTrue(CardSession.IsFaceUp(monster));
            Assert.AreEqual(2, m_Cards.Charges(monster));
            Assert.AreEqual(2, m_Cards.Expedition.TurnNumber);
            Assert.IsFalse(m_Cards.Expedition.CanAct);

            m_Animator.Finish();
            Assert.IsTrue(m_Cards.Expedition.CanAct);
            Assert.That(m_Cards.Expedition.GetTakeableCards(), Does.Contain(hero));
        }

        [UnityTest]
        public IEnumerator HeroOnExit_ExpeditionEndsAfterWaveBeforeFlips()
        {
            var hero = StartExpedition();
            m_Cards.Place(m_Kit.Exit, "a2");
            var closed = new[] { "b1", "b2" }.Select(cell => m_Cards.Place(m_Kit.Beta, cell, faceUp: false)).ToArray();
            var opened = RecordOpened(closed);

            var play = Play(hero, "a2");
            m_Animator.Finish();

            Assert.IsNull(m_Cards.Expedition.PendingEnd, "the result waits for the wave");
            Assert.That(opened, Is.EqualTo(closed.Take(1)));

            yield return CardSession.WaitComplete(play);

            Assert.That(opened, Is.EqualTo(closed));
            Assert.AreEqual(ExpeditionResult.Victory, m_Cards.Expedition.PendingEnd?.Result);
            Assert.IsFalse(m_Cards.Runner.IsIdle, "the flips are still going");

            m_Animator.Finish();

            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
            Assert.IsFalse(
                m_Cards.Trace.Entries.Any(entry => entry.EndsWith("OnFlipped")),
                "the cards are destroyed with the expedition");
        }

        // Ошибка в логе роняет тест сама
        [UnityTest]
        public IEnumerator RevealAround_SessionDisposedDuringWave_Stops()
        {
            var hero = StartExpedition();
            m_Cards.Place(m_Kit.Plain, "a2");
            var closed = new[] { "b1", "b2" }.Select(cell => m_Cards.Place(m_Kit.Beta, cell, faceUp: false)).ToArray();
            var opened = RecordOpened(closed);
            var play = Play(hero, "a2");
            m_Animator.Finish();
            Assert.AreEqual(1, opened.Count);

            m_Cards.Dispose();
            m_Cards = null;
            Assert.IsInstanceOf<OperationCanceledException>(play.Exception, "canceled at once");

            var end = Time.realtimeSinceStartup + LongerThanPause;
            while (Time.realtimeSinceStartup < end)
                yield return null;

            Assert.AreEqual(1, opened.Count, "the wave is over");
        }

        // Анимации не завершаются: волну ведет только wait
        [UnityTest]
        public IEnumerator Wave_ForEachWithBackgroundAndWait_OpensOneByOne()
        {
            Open();
            var cards = new[] { "a1", "a2", "a3" }.Select(cell => m_Cards.Place(m_Kit.Alpha, cell, faceUp: false)).ToArray();
            var opened = RecordOpened(cards);

            var run = RunScript(
                null,
                "for each card in [cards in [field slots]]",
                "    background",
                "        reveal [iterating card]",
                "    wait 0.05s");

            Assert.That(opened, Is.EqualTo(cards.Take(1)), "the next card waits for the pause");
            yield return CardSession.WaitComplete(run);

            Assert.That(opened, Is.EqualTo(cards));
            Assert.AreEqual(cards.Length, m_Cards.Runner.ActiveCount, "the flips are still going");
        }

        // Карты по порядку открытия в модели
        private static List<Entity> RecordOpened(IEnumerable<Entity> cards)
        {
            var opened = new List<Entity>();
            foreach (var card in cards)
                card.GetRequired<CardBrain>().FaceChanged += _ => opened.Add(card);

            return opened;
        }

        private Probe RunScript(Entity active, params string[] lines)
        {
            var context = m_Cards.Runner.RootContext;
            if (active != null)
                context = context.With(new ActiveCard(active));

            var file = m_Cards.Parse(lines);
            return Probe.Watch(m_Cards.Runner.Run(file, "Start", context));
        }

        // Lucia на a1, раздача без анимаций; дальше анимации завершает Finish
        private Entity StartExpedition()
        {
            var lucia = m_Kit.ContentModel("Entities/Heroes/Lucia.asset");
            m_Cards = new CardSession(m_Kit, m_Kit.NewSession(expeditionSlots: false));
            var hero = m_Cards.Slots.Create(lucia, m_Cards.Slots.Inventory);
            CardSession.Complete(m_Cards.Expedition.Start(m_Kit.Location, hero));
            m_Cards.Trace.Clear();
            AttachAnimator();
            return hero;
        }

        private Probe Play(Entity card, string cell)
        {
            var play = m_Cards.Expedition.Play(card, m_Cards.Cell(cell));
            return Probe.Watch(play.AsUniTask());
        }

#endregion


#region Background show

        private const string PlayAction = "spine play \"Action_1\" in [active card]";

        // После перемещения - анимация, которую никто не ждет
        private const string ShowingMonsterScript =
            "OnStep:\n" +
            "    call Monsters.CrossMovement\n" +
            "    background\n" +
            "        " + PlayAction + "\n" +
            "        " + PlayAction + "\n" +
            "    if [[card under [active card]] == [hero]]\n" +
            "        end expedition with defeat\n";

        [Test]
        public void ShowInBackground_NextMonsterAndPlayerDoNotWait()
        {
            using var spine = new SpineTestKit();
            var model = AddShowingMonster(spine);
            var hero = StartOpenedExpedition();
            m_Cards.Place(m_Kit.Plain, "a2");
            var first = m_Cards.Place(model, "c2");
            var second = m_Cards.Place(model, "c3");
            var idle = 0;
            m_Cards.Runner.BecameIdle += () => idle++;

            var play = Play(hero, "a2");
            m_Animator.Finish();
            Assert.AreSame(m_Cards.Cell("b2"), m_Cards.Slots.GetSlot(first));
            Assert.AreSame(m_Cards.Cell("c3"), m_Cards.Slots.GetSlot(second), "waits for the move of the first one");

            m_Animator.Finish();
            Assert.AreEqual(1, m_Animator.SpineCount);
            Assert.AreSame(m_Cards.Cell("b3"), m_Cards.Slots.GetSlot(second), "does not wait for the animation");

            m_Animator.Finish();
            Assert.IsTrue(play.IsCompleted);
            Assert.AreEqual(2, m_Cards.Runner.ActiveCount, "both animations are still going");
            Assert.IsTrue(m_Cards.Expedition.CanAct);
            Assert.IsTrue(m_Cards.Runner.IsIdle);
            Assert.AreEqual(1, idle);

            // Следующий ход - во время анимаций прежнего
            m_Cards.Place(m_Kit.Plain, "a1");
            var next = Play(hero, "a1");
            for (var i = 0; i < 3; i++)
                m_Animator.Finish();

            Assert.IsTrue(next.IsCompleted);
            Assert.AreEqual(3, m_Cards.Expedition.TurnNumber);
            Assert.AreEqual(4, m_Cards.Runner.ActiveCount);
            Assert.AreEqual(2, idle);

            m_Animator.FinishSpine();
            m_Animator.FinishSpine();
            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
            Assert.AreEqual(2, idle, "the end of an animation is not a new save point");
        }

        [TestCase("wait 100s", true)]
        [TestCase("// comment", true)]
        [TestCase("log \"message\"", true)]
        [TestCase("spine play \"Action_2\" in [active card]", true)]
        [TestCase("reveal [active card]", false)]
        [TestCase("spine set \"Idle_2\" in [active card]", false)]
        [TestCase("trace [active card] next", false)]
        public void ShowInBackground_WithCommand_CanAct(string command, bool canAct)
        {
            using var spine = new SpineTestKit();
            var model = AddShowingMonster(spine);
            StartOpenedExpedition();
            var monster = m_Cards.Place(model, "c3");

            RunScript(monster, "background", $"    {PlayAction}", $"    {command}");

            Assert.AreEqual(1, m_Cards.Runner.ActiveCount);
            Assert.AreEqual(canAct, m_Cards.Expedition.CanAct);
            Assert.AreEqual(canAct, m_Cards.Runner.IsIdle);

            m_Animator.FinishSpine();
            Assert.IsTrue(m_Cards.Expedition.CanAct);
        }

        // Монстр наступает на героя: его карта уничтожена вместе с полем, остаток блока ничего не делает
        [Test]
        public void ShowInBackground_ExpeditionEnds_RestDoesNothing()
        {
            using var spine = new SpineTestKit();
            var model = AddShowingMonster(spine);
            var hero = StartOpenedExpedition();
            m_Cards.Place(m_Kit.Plain, "a2");
            m_Cards.Place(model, "a3");

            var play = Play(hero, "a2");
            m_Animator.Finish();
            m_Animator.Finish();

            Assert.IsTrue(play.IsCompleted);
            Assert.AreEqual(ExpeditionResult.Defeat, m_Cards.Expedition.PendingEnd?.Result);
            Assert.IsTrue(m_Cards.Runner.IsIdle);
            Assert.AreEqual(1, m_Cards.Runner.ActiveCount);

            m_Animator.FinishSpine();
            Assert.AreEqual(0, m_Animator.SpineCount);
            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
        }

        // Закрытых карт нет: ход героя не ждет волну
        private Entity StartOpenedExpedition()
        {
            var hero = StartExpedition();
            foreach (var card in m_Cards.Slots.Expedition.Field.Cells.SelectMany(cell => cell.Entities))
                card.GetRequired<CardBrain>().SetFaceUp(true);

            return hero;
        }

        private EntityModel AddShowingMonster(SpineTestKit spine)
        {
            var model = spine.Model(m_Kit, "ShowingMonster");
            model.TagList.Add("Monster");
            m_Kit.Script(model.Id, ShowingMonsterScript);
            model.SetScript(model.Id);
            return model;
        }

#endregion

        private int CountOnField()
        {
            return m_Cards.Slots.Expedition.Field.Cells.Sum(cell => cell.Count);
        }

        // Ждет Finish и, для анимаций моделей, FinishSpine: они завершают все текущие ожидания
        private sealed class FakeAnimator : ICardAnimator
        {
            private readonly List<UniTaskCompletionSource> m_Waiting = new List<UniTaskCompletionSource>();
            private readonly List<UniTaskCompletionSource<bool>> m_Spine = new List<UniTaskCompletionSource<bool>>();

            public int SpineCount => m_Spine.Count;

            public UniTask Wait(Entity entity)
            {
                return WaitDealInterval(entity);
            }

            public UniTask<bool> PlaySpine(Entity entity, string animation)
            {
                var source = new UniTaskCompletionSource<bool>();
                m_Spine.Add(source);
                return source.Task;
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

            public void FinishSpine()
            {
                var waiting = m_Spine.ToArray();
                m_Spine.Clear();
                foreach (var source in waiting)
                    source.TrySetResult(true);
            }
        }
    }
}
