using UnityEngine;

namespace TheGrowth.Model.Graphs
{
    // Размеры карты и клетки сетки в локальных единицах графа (x - вдоль оси X графа, y - вдоль Z): по ним считаются фигуры
    public readonly struct FieldMetrics
    {
        // Без конфига настроек поля
        public static readonly FieldMetrics Default = FromStep(FieldConfig.DefaultCardSize, FieldConfig.DefaultGridStep);

        public Vector2 CardSize { get; }

        public Vector2 CellSize { get; }

        public FieldMetrics(Vector2 cardSize, Vector2 cellSize)
        {
            CardSize = cardSize;
            CellSize = cellSize;
        }

        // gridStep - шаг сетки в размерах карты
        public static FieldMetrics FromStep(Vector2 cardSize, float gridStep)
        {
            return new FieldMetrics(cardSize, cardSize * gridStep);
        }
    }
}
