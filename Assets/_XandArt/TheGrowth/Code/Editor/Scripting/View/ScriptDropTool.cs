using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheGrowth.EditorTools.Scripting
{
    // Место, куда можно положить перетаскиваемый блок: перед блоком списка или в конце
    public sealed class ScriptDropSlot
    {
        /// <param name="index">Номер в списке, пока блок стоит на прежнем месте; число блоков - в конец.</param>
        /// <param name="position">Левый край группы и граница строк.</param>
        public ScriptDropSlot(ScriptGroup group, int index, Vector2 position)
        {
            Group = group;
            Index = index;
            Position = position;
        }

        public ScriptGroup Group { get; }

        public int Index { get; }

        public Vector2 Position { get; }
    }

    // Выбор места по положению курсора
    public static class ScriptDropTool
    {
        // Границы строк ближе этого - одна: конец вложенного блока и место после внешней команды
        private const float Tolerance = 4f;

        /// <summary>
        /// Ближайшая по высоте граница строк; если на ней кончается несколько блоков, уровень вложенности - по горизонтали:
        /// самый глубокий, левый край которого не правее курсора. null - мест нет.
        /// </summary>
        public static ScriptDropSlot Find(IReadOnlyList<ScriptDropSlot> slots, Vector2 pointer)
        {
            if (slots.Count == 0)
                return null;

            var distance = slots.Min(slot => GetDistance(slot, pointer));
            var nearest = slots
                .Where(slot => GetDistance(slot, pointer) <= distance + Tolerance)
                .OrderBy(slot => slot.Position.x)
                .ToList();
            return nearest.LastOrDefault(slot => slot.Position.x <= pointer.x) ?? nearest[0];
        }

        private static float GetDistance(ScriptDropSlot slot, Vector2 pointer)
        {
            return Mathf.Abs(slot.Position.y - pointer.y);
        }
    }
}
