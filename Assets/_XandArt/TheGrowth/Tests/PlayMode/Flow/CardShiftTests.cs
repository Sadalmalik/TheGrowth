using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.PlayMode.Flow
{
    /// <summary>
    /// Сдвиг карт руки по очереди в настоящей сцене экспедиции: 7 карт, вынута или добавлена карта, новое изменение во время
    /// сдвига, взятая карта, ожидание моделью, выход из локации. Кадр - ровно <see cref="Frame"/> секунд.
    /// </summary>
    public sealed class CardShiftTests : ExpeditionSceneFixture
    {
        private const int Count = 7;
        private const float Frame = 0.01f;
        private const float Interval = 0.05f;
        private const int IntervalFrames = 5;
        private const int LongEnough = 100;

        private SlotsConfig m_Slots;
        private int m_Capacity;
        private CardAnimationSet m_Animations;
        private float m_Interval;
        private ShiftOrder m_Order;

        private Slot Hand => Slots.Expedition.Hand;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // В руку контента 7 карт не помещается; правила читаются при создании сессии
            m_Slots = Content.GetAll<SlotsConfig>().Single();
            m_Capacity = m_Slots.HandCapacity;
            m_Slots.SetCapacities(m_Slots.InventoryCapacity, 0);
            yield return EnterExpedition();

            m_Animations = Flow.Location.Get<CardViewPool>().Config.Animations;
            m_Interval = m_Animations.ShiftInterval;
            m_Order = m_Animations.ShiftOrder;
            m_Animations.SetShift(Interval, ShiftOrder.FromChange);

            // Шаг карт постоянный: едут все; в тесном ряду крайняя карта стоит на конце кривой
            JsonUtility.FromJsonOverwrite("{\"m_MaxStep\":0.1}", Presenter.FindSlot(Hand.Id).Layout);

            Time.captureDeltaTime = Frame;
            while (Hand.Count < Count)
                Slots.Create(Slots.Expedition.Hero.Model, Hand);

            yield return Skip(LongEnough);
            AssertInPlace();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;

            // SetUp мог не дойти до конца
            if (m_Slots != null)
                m_Slots.SetCapacities(m_Slots.InventoryCapacity, m_Capacity);

            if (m_Animations != null)
                m_Animations.SetShift(m_Interval, m_Order);
        }

        [UnityTest]
        public IEnumerator Taken_FromNeighbours()
        {
            var cards = Hand.Entities.ToArray();
            var starts = new Dictionary<Entity, int>();
            Presenter.Hold(cards[2]);

            yield return Record(starts);

            AssertTurns(starts, cards, 1, 0, -1, 0, 1, 2, 3);
            AssertInPlace(cards[2]);
        }

        [UnityTest]
        public IEnumerator Removed_FromNeighbours([Values] bool isDestroyed)
        {
            var cards = Hand.Entities.ToArray();
            var starts = new Dictionary<Entity, int>();
            if (isDestroyed)
                Flow.Session.Get<EntityRegistry>().Destroy(cards[2]);
            else
                Slots.Move(cards[2], Slots.Inventory);

            yield return Record(starts);

            AssertTurns(starts, cards, 1, 0, -1, 0, 1, 2, 3);
            AssertInPlace();
        }

        [UnityTest]
        public IEnumerator Added_FromNeighbours()
        {
            var cards = Hand.Entities.ToArray();
            var starts = new Dictionary<Entity, int>();
            Slots.Create(cards[0].Model, Hand, 2);

            yield return Record(starts);

            AssertTurns(starts, cards, 1, 0, 0, 1, 2, 3, 4);
            AssertInPlace();
        }

        [UnityTest]
        public IEnumerator Order_FromSettings([Values(ShiftOrder.LeftToRight, ShiftOrder.RightToLeft)] ShiftOrder order)
        {
            m_Animations.SetShift(Interval, order);
            var cards = Hand.Entities.ToArray();
            var starts = new Dictionary<Entity, int>();
            Presenter.Hold(cards[2]);

            yield return Record(starts);

            if (order == ShiftOrder.LeftToRight)
                AssertTurns(starts, cards, 0, 1, -1, 2, 3, 4, 5);
            else
                AssertTurns(starts, cards, 5, 4, -1, 3, 2, 1, 0);
        }

        [UnityTest]
        public IEnumerator NoInterval_AllAtOnce()
        {
            m_Animations.SetShift(0f, ShiftOrder.FromChange);
            var cards = Hand.Entities.ToArray();
            var starts = new Dictionary<Entity, int>();
            Presenter.Hold(cards[2]);

            yield return Record(starts);

            AssertTurns(starts, cards, 0, 0, -1, 0, 0, 0, 0);
        }

        // Едущие карты не замирают, ожидающие встают в новую очередь, взятая из очереди стоит, пока ее не поведут
        [UnityTest]
        public IEnumerator ChangeDuringShift_AllReachNewPlaces()
        {
            var cards = Hand.Entities.ToArray();
            Presenter.Hold(cards[2]);
            yield return Skip(3);

            var held = GetPosition(cards[6]);
            var moving = GetPosition(cards[3]);
            Presenter.Hold(cards[6]);
            Slots.Move(cards[0], Slots.Inventory);
            yield return Skip(1);
            Assert.AreNotEqual(moving, GetPosition(cards[3]), "the moving card goes on");

            yield return Skip(LongEnough);
            Assert.AreEqual(held, GetPosition(cards[6]), "the taken card stands");
            AssertInPlace(cards[2], cards[6]);
        }

        // Ряд вернулся к прежнему виду раньше очереди: карты, не успевшие тронуться, стоят
        [UnityTest]
        public IEnumerator TakenAndReturned_WaitingCardsStand()
        {
            var cards = Hand.Entities.ToArray();
            var starts = new Dictionary<Entity, int>();
            Presenter.Hold(cards[2]);
            Assert.IsTrue(Presenter.Release(cards[2]));

            yield return Record(starts);

            Assert.That(starts.Keys, Is.SubsetOf(new[] { cards[1], cards[2], cards[3] }));
            AssertInPlace();
        }

        [UnityTest]
        public IEnumerator DestroyedWhileWaiting_DisappearsInPlace()
        {
            var cards = Hand.Entities.ToArray();
            var view = Presenter.FindCard(cards[6]);
            var position = GetPosition(cards[6]);
            Presenter.Hold(cards[2]);
            Flow.Session.Get<EntityRegistry>().Destroy(cards[6]);

            while (view.Entity != null)
            {
                Assert.AreEqual(position, view.transform.localPosition);
                yield return null;
            }

            yield return Skip(LongEnough);
            AssertInPlace(cards[2]);
        }

        // Модель ждет только свою карту: очередь соседних ее не задерживает, а сдвиг карты в полете ожидания не обрывает
        [UnityTest]
        public IEnumerator Wait_OnlyOwnMovement()
        {
            var cards = Hand.Entities.ToArray();
            var card = cards[6];
            Slots.Move(card, Slots.Expedition.Field.Cells[0]);
            Assert.AreEqual(UniTaskStatus.Succeeded, Presenter.FindCard(cards[0]).WaitIdle().Status, "the shift is not awaited");
            yield return Skip(LongEnough);

            Slots.Move(card, Hand);
            yield return Skip(3);
            Slots.Create(card.Model, Hand, 0);
            var position = GetPosition(card);
            var wait = Presenter.FindCard(card).WaitIdle().Preserve();
            yield return Skip(1);
            Assert.AreNotEqual(position, GetPosition(card), "the flying card doesn't stop");
            Assert.AreEqual(UniTaskStatus.Pending, wait.Status);

            // Дольше самого сдвига (профиль Shift) ожидания нет
            var limit = Mathf.CeilToInt(m_Animations.Shift.time / Frame) + 2;
            yield return Skip(limit);
            Assert.AreEqual(UniTaskStatus.Succeeded, wait.Status);
            AssertAt(GetPlace(card), card);
        }

        // Ошибка в логе роняет тест сама
        [UnityTest]
        public IEnumerator LocationClosedWhileWaiting_ViewsReleased()
        {
            m_Animations.SetShift(1000f, ShiftOrder.FromChange);
            var cards = Hand.Entities.ToArray();
            var pool = Flow.Location.Get<CardViewPool>();
            var view = Presenter.FindCard(cards[6]);
            var position = GetPosition(cards[6]);
            Slots.Move(cards[2], Slots.Inventory);
            yield return Skip(LongEnough);
            Assert.AreEqual(position, GetPosition(cards[6]), "the card waits for its turn");

            Flow.Request(new ExitToMenuRequest()).Forget();
            yield return WaitUntil(() => Flow is { State: FlowState.MainMenu, IsTransitioning: false });
            yield return Skip(LongEnough);

            Assert.AreEqual(0, pool.CountActive);
            Assert.IsNull(view.Entity);
        }

        // Кадр, в котором карта тронулась
        private IEnumerator Record(Dictionary<Entity, int> starts)
        {
            var positions = Hand.Entities
                .Where(card => Presenter.FindCard(card) != null)
                .ToDictionary(card => card, GetPosition);
            for (var frame = 0; frame < LongEnough; frame++)
            {
                yield return null;
                foreach (var (card, position) in positions)
                {
                    if (!starts.ContainsKey(card) && GetPosition(card) != position)
                        starts.Add(card, frame);
                }
            }
        }

        // turns: очередь карты, -1 - карта не едет; кадр начала - с точностью до одного
        private static void AssertTurns(Dictionary<Entity, int> starts, Entity[] cards, params int[] turns)
        {
            var first = starts.Values.Min();
            for (var i = 0; i < cards.Length; i++)
            {
                Assert.AreEqual(turns[i] >= 0, starts.TryGetValue(cards[i], out int start), $"card {i + 1} moves");
                if (turns[i] >= 0)
                    Assert.That(start - first, Is.EqualTo(turns[i] * IntervalFrames).Within(1), $"card {i + 1}");
            }
        }

        // Все карты руки, кроме взятых, стоят на местах раскладки
        private void AssertInPlace(params Entity[] held)
        {
            foreach (var card in Hand.Entities.Except(held))
                AssertAt(GetPlace(card, held), card);
        }

        private void AssertAt(Vector3 place, Entity card)
        {
            Assert.Less(Vector3.Distance(place, GetPosition(card)), 0.0001f, $"{card} is on its place");
        }

        private Vector3 GetPlace(Entity card, params Entity[] held)
        {
            var cards = Hand.Entities.Except(held).ToList();
            var thickness = Flow.Location.Get<CardViewPool>().Config.Thickness;
            return Presenter.FindSlot(Hand.Id).Layout.GetPose(cards.IndexOf(card), cards.Count, thickness).position;
        }

        private Vector3 GetPosition(Entity card)
        {
            return Presenter.FindCard(card).transform.localPosition;
        }

        private static IEnumerator Skip(int frames)
        {
            for (var i = 0; i < frames; i++)
                yield return null;
        }
    }
}
