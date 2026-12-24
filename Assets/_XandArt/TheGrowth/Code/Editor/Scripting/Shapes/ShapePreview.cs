using System.Collections.Generic;
using TheGrowth.Core.Scripting;
using UnityEngine;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Фигура выражения на тестовой сетке: квадрат <see cref="Size"/> x <see cref="Size"/> клеток, в средней - карта, вокруг
    /// которой фигура. Строка 0 - верхняя (+Z поля), столбец 0 - левый (-X).
    /// </summary>
    public sealed class ShapePreview
    {
        private readonly bool[,] m_Cells;

        internal ShapePreview(
            IReadOnlyList<ScriptNode> nodes,
            Vector2 step,
            bool[,] cells,
            bool isEmpty,
            bool isCropped)
        {
            Nodes = nodes;
            Step = step;
            m_Cells = cells;
            IsEmpty = isEmpty;
            IsCropped = isCropped;
        }

        // Узлы, которые выделяются в дереве: фигуры slots in и сами slots around
        public IReadOnlyList<ScriptNode> Nodes { get; }

        // Шаг сетки в метрах: x - между столбцами, y - между строками
        public Vector2 Step { get; }

        // Клеток по стороне, нечетное
        public int Size => m_Cells.GetLength(0);

        // Столбец и строка карты
        public int Center => Size / 2;

        // Кроме клетки карты, на самой большой сетке клеток фигуры нет
        public bool IsEmpty { get; }

        // Фигура больше самой большой сетки
        public bool IsCropped { get; }

        public bool Contains(int column, int row)
        {
            return m_Cells[column, row];
        }
    }
}
