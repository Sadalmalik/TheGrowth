using System;
using NUnit.Framework;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Slots;

namespace TheGrowth.Tests.EditMode.Presentation
{
    // Очередь сдвига карт ряда (RowShiftTool): три порядка, место изменения, стоящие карты
    public sealed class RowShiftToolTests
    {
        private static readonly int[] Six = { 0, 1, 2, 3, 4, 5 };

        [Test]
        public void LeftToRight()
        {
            Assert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, RowShiftTool.GetTurns(Six, ShiftOrder.LeftToRight, 1.5f));
        }

        [Test]
        public void RightToLeft()
        {
            Assert.AreEqual(new[] { 5, 4, 3, 2, 1, 0 }, RowShiftTool.GetTurns(Six, ShiftOrder.RightToLeft, 1.5f));
        }

        // Из 7 карт вынута 3-я: первыми 2 и 4, потом 1 и 5, 6, 7
        [Test]
        public void FromChange_Removed_NeighboursFirst()
        {
            Assert.AreEqual(new[] { 1, 0, 0, 1, 2, 3 }, RowShiftTool.GetTurns(Six, ShiftOrder.FromChange, 1.5f));
        }

        [Test]
        public void FromChange_RemovedFirstOrLast_OneByOne()
        {
            Assert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, RowShiftTool.GetTurns(Six, ShiftOrder.FromChange, -0.5f));
            Assert.AreEqual(new[] { 5, 4, 3, 2, 1, 0 }, RowShiftTool.GetTurns(Six, ShiftOrder.FromChange, 5.5f));
        }

        // Добавленная карта на месте 2 едет сама и в очереди не участвует
        [Test]
        public void FromChange_Added_NeighboursFirst()
        {
            Assert.AreEqual(new[] { 1, 0, 0, 1, 2 }, RowShiftTool.GetTurns(new[] { 0, 1, 3, 4, 5 }, ShiftOrder.FromChange, 2f));
        }

        [TestCase(ShiftOrder.LeftToRight, new[] { 0, 1, 2 })]
        [TestCase(ShiftOrder.RightToLeft, new[] { 2, 1, 0 })]
        [TestCase(ShiftOrder.FromChange, new[] { 1, 0, 2 })]
        public void StandingCards_NoPauses(ShiftOrder order, int[] expected)
        {
            Assert.AreEqual(expected, RowShiftTool.GetTurns(new[] { 0, 3, 5 }, order, 2f));
        }

        [Test]
        public void NoCards_NoTurns()
        {
            Assert.IsEmpty(RowShiftTool.GetTurns(Array.Empty<int>(), ShiftOrder.FromChange, 0f));
        }
    }
}
