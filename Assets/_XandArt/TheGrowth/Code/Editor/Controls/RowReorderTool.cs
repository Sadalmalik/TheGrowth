using System.Collections.Generic;
using UnityEngine;

namespace TheGrowth.EditorTools.Controls
{
    // Место строки при перетаскивании: по положению курсора и границам строк
    public static class RowReorderTool
    {
        /// <summary>
        /// Куда вставить: 0 - перед первой строкой, число строк - после последней. Граница - середина строки.
        /// </summary>
        /// <param name="rows">Раскладка строк сверху вниз.</param>
        public static int GetInsertIndex(IReadOnlyList<Rect> rows, float pointer)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (pointer < rows[i].center.y)
                    return i;
            }

            return rows.Count;
        }

        // Индекс строки после переноса: место вставки считается вместе с самой строкой
        public static int GetTargetIndex(int from, int insertIndex)
        {
            return insertIndex > from ? insertIndex - 1 : insertIndex;
        }

        // Куда попадает строка index после переноса from -> to
        public static int Follow(int index, int from, int to)
        {
            if (index == from)
                return to;

            if (from < index && index <= to)
                return index - 1;

            return to <= index && index < from ? index + 1 : index;
        }
    }
}
