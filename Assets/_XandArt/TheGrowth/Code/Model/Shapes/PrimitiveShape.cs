using System.Globalization;
using TheGrowth.Model.Graphs;
using UnityEngine;

namespace TheGrowth.Model.Shapes
{
    /// <summary>
    /// Фигура с размером в метрах или в клетках. Геометрия одна: в клетках она считается в координатах "смещение / размер
    /// клетки" (<see cref="FieldMetrics.CellSize"/>), поэтому поворот, масштаб и угол линии - тоже в клетках.
    /// </summary>
    public abstract class PrimitiveShape : Shape
    {
        // Допуск границ в клетках: слоты сетки могут стоять неточно
        public const double CellTolerance = 0.05;

        private const double CellLineHalfWidth = 0.5;

        public ShapeUnit Unit { get; }

        protected PrimitiveShape(ShapeUnit unit)
        {
            Unit = unit;
        }

        public sealed override bool Contains(Vector2 point, FieldMetrics metrics)
        {
            return Unit == ShapeUnit.Cells
                ? Contains(point / metrics.CellSize, CellLineHalfWidth, CellTolerance)
                : Contains(point, metrics.CardSize.x * 0.5, Tolerance);
        }

        /// <param name="point">Смещение от центра фигуры в единицах фигуры.</param>
        /// <param name="lineHalfWidth">Половина ширины линии (<see cref="LineShape"/>) в единицах фигуры.</param>
        /// <param name="tolerance">Допуск границ в единицах фигуры.</param>
        protected abstract bool Contains(Vector2 point, double lineHalfWidth, double tolerance);

        // Размер с единицей, как в скрипте: 2.5m, 2 cells
        internal static string FormatSize(float size, ShapeUnit unit)
        {
            var text = size.ToString(CultureInfo.InvariantCulture);
            return unit == ShapeUnit.Cells ? $"{text} cells" : $"{text}m";
        }
    }
}
