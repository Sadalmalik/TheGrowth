using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Entities;
using TheGrowth.Presentation.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Волна переворотов в настоящей сцене экспедиции: карты поля, повернутые в одном кадре, переворачиваются по очереди;
    /// ожидание моделью; перемещение, уничтожение, новый переворот и выход из локации до очереди карты. Кадр - ровно
    /// <see cref="Frame"/> секунд.
    /// </summary>
    public sealed class CardFlipWaveTests : ExpeditionSceneFixture
    {
        private const int Count = 5;
        private const float Frame = 0.01f;
        private const float Interval = 0.05f;
        private const int IntervalFrames = 5;
        private const int LongEnough = 100;

        // Очередь второй и следующих карт за время теста не подойдет
        private const float NeverInterval = 1000f;

        private CardAnimationSet m_Animations;
        private float m_Interval;
        private Entity[] m_Field;

        private int FlipFrames => Mathf.CeilToInt(m_Animations.Flip.time / Frame);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return EnterExpedition();

            m_Animations = Flow.Location.Get<CardViewPool>().Config.Animations;
            m_Interval = m_Animations.FlipInterval;
            m_Animations.SetFlipInterval(0f);
            Time.captureDeltaTime = Frame;

            m_Field = Slots.Expedition.Field.Cells
                .Where(cell => cell.Count == 1)
                .Select(cell => cell.Entities[0])
                .Take(Count)
                .ToArray();
            Assert.AreEqual(Count, m_Field.Length, "cards on the field");
            Turn(isFaceUp: false, m_Field);
            yield return Skip(LongEnough);

            foreach (var card in m_Field)
                AssertShown(card, isFaceUp: false);

            m_Animations.SetFlipInterval(Interval);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;

            // SetUp мог не дойти до конца
            if (m_Animations != null)
                m_Animations.SetFlipInterval(m_Interval);
        }

#region Queue

        // Порядок - по началу переворота, а не по месту карты
        [UnityTest]
        public IEnumerator SameFrame_OneByOneInOrder()
        {
            var cards = m_Field.Reverse().ToArray();
            var starts = new Dictionary<Entity, int>();
            Turn(isFaceUp: true, cards);

            yield return Record(starts);

            AssertStarts(starts, cards, 0, 1, 2, 3, 4);
            foreach (var card in cards)
                AssertShown(card, isFaceUp: true);
        }

        [UnityTest]
        public IEnumerator NoInterval_AllAtOnce()
        {
            m_Animations.SetFlipInterval(0f);
            var starts = new Dictionary<Entity, int>();
            Turn(isFaceUp: true, m_Field);

            yield return Record(starts);

            AssertStarts(starts, m_Field, 0, 0, 0, 0, 0);
        }

        // Одиночный переворот идет без задержки, хотя волна прошлого кадра не закончилась
        [UnityTest]
        public IEnumerator NextFrame_NewWave()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            Turn(isFaceUp: true, m_Field[0], m_Field[1], m_Field[2]);
            yield return Skip(1);

            var starts = new Dictionary<Entity, int>();
            Turn(isFaceUp: true, m_Field[3]);
            yield return Record(starts);

            AssertStarts(starts, new[] { m_Field[3] }, 0);
            AssertShown(m_Field[3], isFaceUp: true);
            AssertShown(m_Field[1], isFaceUp: false);
            AssertShown(m_Field[2], isFaceUp: false);
        }

        [UnityTest]
        public IEnumerator Wait_IncludesDelay()
        {
            Turn(isFaceUp: true, m_Field);
            var first = Presenter.FindCard(m_Field[0]).WaitIdle().Preserve();
            var last = Presenter.FindCard(m_Field[Count - 1]).WaitIdle().Preserve();

            yield return Skip(FlipFrames + 2);
            Assert.AreEqual(UniTaskStatus.Succeeded, first.Status);
            Assert.AreEqual(UniTaskStatus.Pending, last.Status);

            yield return Skip((Count - 1) * IntervalFrames);
            Assert.AreEqual(UniTaskStatus.Succeeded, last.Status);
            AssertShown(m_Field[Count - 1], isFaceUp: true);
        }

#endregion


#region Moves and new flips

        [UnityTest]
        public IEnumerator MovedWhileWaiting_FlipsInFlight()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var card = m_Field[1];
            Turn(isFaceUp: true, m_Field);
            var wait = Presenter.FindCard(card).WaitIdle().Preserve();
            yield return Skip(3);

            var to = Slots.GetSlot(m_Field[3]);
            Slots.Move(card, to);
            yield return Skip(1);
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status);

            yield return Skip(LongEnough);
            Assert.AreEqual(UniTaskStatus.Succeeded, wait.Status);
            AssertShown(card, isFaceUp: true);
            Assert.AreSame(Presenter.FindSlot(to.Id).transform, Presenter.FindCard(card).transform.parent);
        }

        // Колода кладет рубашкой: переворот снимается внутри перемещения, ожидание продолжается до конца полета
        [UnityTest]
        public IEnumerator MovedToFaceDownSlotWhileWaiting_WaitsForFlight()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var card = m_Field[1];
            var deck = Slots.Expedition.Deck;
            Turn(isFaceUp: true, m_Field);
            var wait = Presenter.FindCard(card).WaitIdle().Preserve();
            yield return Skip(3);

            Slots.Move(card, deck);
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status);
            yield return Skip(3);
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status);
            AssertShown(card, isFaceUp: false);

            yield return Skip(LongEnough);
            Assert.AreEqual(UniTaskStatus.Succeeded, wait.Status);
            AssertShown(card, isFaceUp: false);
            Assert.AreSame(Presenter.FindSlot(deck.Id).transform, Presenter.FindCard(card).transform.parent);
        }

        // Переворот в кадре начала перемещения, но после него
        [UnityTest]
        public IEnumerator FlippedAfterMove_FlipsInFlight()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var card = m_Field[1];
            Turn(isFaceUp: true, m_Field[0]);
            Slots.Move(card, Slots.GetSlot(m_Field[3]));
            Turn(isFaceUp: true, card);
            yield return Skip(LongEnough);

            AssertShown(card, isFaceUp: true);
        }

        [UnityTest]
        public IEnumerator FlippedBackWhileWaiting_Stands()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var card = m_Field[1];
            Turn(isFaceUp: true, m_Field);
            var wait = Presenter.FindCard(card).WaitIdle().Preserve();
            yield return Skip(3);

            var starts = new Dictionary<Entity, int>();
            Turn(isFaceUp: false, card);
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status, "not inside the model event");
            yield return Skip(2);
            Assert.AreEqual(UniTaskStatus.Succeeded, wait.Status);
            yield return Record(starts);
            Assert.IsFalse(starts.ContainsKey(card));
            AssertShown(card, isFaceUp: false);

            Turn(isFaceUp: true, card);
            yield return Skip(LongEnough);
            AssertShown(card, isFaceUp: true);
        }

        // Карта на полпути поворачивает обратно сразу, хотя в этом кадре перевернута и другая
        [UnityTest]
        public IEnumerator FlippedBackWhileTurning_DoesNotStop()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var card = m_Field[0];
            Turn(isFaceUp: true, card);
            yield return Skip(FlipFrames / 2);

            var rotation = GetRotation(card);
            Turn(isFaceUp: true, m_Field[1]);
            Turn(isFaceUp: false, card);
            yield return Skip(2);
            Assert.AreNotEqual(rotation, GetRotation(card));

            yield return Skip(LongEnough);
            AssertShown(card, isFaceUp: false);
            AssertShown(m_Field[1], isFaceUp: true);
        }

#endregion


#region View lifetime

        // Вьюха выдана другой карте в том же кадре, в котором снят переворот прежней
        [UnityTest]
        public IEnumerator ReusedAfterFlipBack_WaitsForOwnFlip()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var pool = Flow.Location.Get<CardViewPool>();
            var view = CreateFlippedBack(pool);
            pool.Release(view);
            var other = CreateHidden();
            var reused = pool.Get(other, Presenter.FindSlot(Slots.Expedition.Deck.Id).transform);
            Assert.AreSame(view, reused);

            yield return Skip(1);
            Turn(!other.GetRequired<CardBrain>().IsFaceUp, other);
            var wait = view.WaitIdle().Preserve();
            yield return Skip(3);
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status);

            yield return Skip(LongEnough);
            Assert.AreEqual(UniTaskStatus.Succeeded, wait.Status);
            Assert.AreEqual(UniTaskStatus.Succeeded, view.WaitIdle().Status);
            pool.Release(view);
        }

        // Ошибка в логе роняет тест сама
        [UnityTest]
        public IEnumerator ViewDestroyedAfterFlipBack_WaitCompletes()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var view = CreateFlippedBack(Flow.Location.Get<CardViewPool>());
            var wait = view.WaitIdle().Preserve();
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status);

            Object.DestroyImmediate(view.gameObject);
            yield return Skip(2);

            Assert.AreEqual(UniTaskStatus.Succeeded, wait.Status);
        }

        [UnityTest]
        public IEnumerator DestroyedWhileWaiting_ViewReleased()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var card = m_Field[1];
            var view = Presenter.FindCard(card);
            Turn(isFaceUp: true, m_Field);
            var wait = view.WaitIdle().Preserve();
            yield return Skip(3);

            Flow.Session.Get<EntityRegistry>().Destroy(card);
            yield return Skip(LongEnough);

            Assert.IsNull(view.Entity);
            Assert.AreEqual(UniTaskStatus.Succeeded, wait.Status);
        }

        // Ошибка в логе роняет тест сама
        [UnityTest]
        public IEnumerator LocationClosedWhileWaiting_WaitCanceled()
        {
            m_Animations.SetFlipInterval(NeverInterval);
            var cards = Flow.Session.Get<CardSystem>();
            var pool = Flow.Location.Get<CardViewPool>();
            var view = Presenter.FindCard(m_Field[1]);
            Turn(isFaceUp: true, m_Field[0]);
            var flip = cards.SetFaceUp(m_Field[1], faceUp: true).Preserve();
            yield return Skip(LongEnough);
            Assert.AreEqual(UniTaskStatus.Pending, flip.Status);
            AssertShown(m_Field[1], isFaceUp: false);

            Flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.MainMenu, IsTransitioning: false });
            yield return Skip(LongEnough);

            Assert.AreEqual(UniTaskStatus.Canceled, flip.Status);
            Assert.AreEqual(0, pool.CountActive);
            Assert.IsNull(view.Entity);
        }

        // Отдельная вьюха карты, переворот которой снят до своей очереди в этом кадре
        private CardView CreateFlippedBack(CardViewPool pool)
        {
            var card = CreateHidden();
            var view = pool.Get(card, Presenter.FindSlot(Slots.Expedition.Deck.Id).transform);
            bool isFaceUp = card.GetRequired<CardBrain>().IsFaceUp;
            Turn(isFaceUp: true, m_Field[0]);
            Turn(!isFaceUp, card);
            Turn(isFaceUp, card);
            return view;
        }

        // У инвентаря нет вьюхи: презентер карту не показывает
        private Entity CreateHidden()
        {
            return Slots.Create(m_Field[0].Model, Slots.Inventory);
        }

#endregion


#region Helpers

        private static void Turn(bool isFaceUp, params Entity[] cards)
        {
            foreach (var card in cards)
                card.GetRequired<CardBrain>().SetFaceUp(isFaceUp);
        }

        // Кадр, в котором карта начала переворот
        private IEnumerator Record(Dictionary<Entity, int> starts)
        {
            var rotations = m_Field.ToDictionary(card => card, GetRotation);
            for (var frame = 0; frame < LongEnough; frame++)
            {
                yield return null;
                foreach (var (card, rotation) in rotations)
                {
                    if (!starts.ContainsKey(card) && GetRotation(card) != rotation)
                        starts.Add(card, frame);
                }
            }
        }

        // turns: очередь карты; кадр начала - с точностью до одного, первая карта - без задержки
        private static void AssertStarts(Dictionary<Entity, int> starts, Entity[] cards, params int[] turns)
        {
            var first = starts.Values.Min();
            Assert.Less(first, IntervalFrames, "the first card doesn't wait");
            for (var i = 0; i < cards.Length; i++)
            {
                Assert.IsTrue(starts.TryGetValue(cards[i], out int start), $"card {i + 1} turns");
                Assert.That(start - first, Is.EqualTo(turns[i] * IntervalFrames).Within(1), $"card {i + 1}");
            }
        }

        private void AssertShown(Entity card, bool isFaceUp)
        {
            var angle = Quaternion.Angle(CardView.GetFlipRotation(isFaceUp), GetRotation(card));
            Assert.Less(angle, 0.1f, $"{card} is shown face {(isFaceUp ? "up" : "down")}");
        }

        private Quaternion GetRotation(Entity card)
        {
            return Presenter.FindCard(card).Flip.localRotation;
        }

        private static IEnumerator Skip(int frames)
        {
            for (var i = 0; i < frames; i++)
                yield return null;
        }

#endregion
    }
}
