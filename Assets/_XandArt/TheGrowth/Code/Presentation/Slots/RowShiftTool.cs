using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Presentation.Cards;
using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    // Очередь сдвига карт ряда
    public static class RowShiftTool
    {
        // Очереди с 0 без пропусков, равноудаленные от change едут вместе; у вынутой карты change - между соседями
        public static int[] GetTurns(IReadOnlyList<int> cards, ShiftOrder order, float change)
        {
            var distances = cards.Select(card => GetDistance(card, order, change)).ToList();
            var turns = distances.Distinct().OrderBy(distance => distance).ToList();
            return distances.Select(distance => turns.IndexOf(distance)).ToArray();
        }

        private static float GetDistance(int card, ShiftOrder order, float change)
        {
            return order switch
            {
                ShiftOrder.LeftToRight => card,
                ShiftOrder.RightToLeft => -card,
                ShiftOrder.FromChange => Mathf.Abs(card - change),
                _ => throw new ArgumentOutOfRangeException(nameof(order), order, null),
            };
        }
    }
}
