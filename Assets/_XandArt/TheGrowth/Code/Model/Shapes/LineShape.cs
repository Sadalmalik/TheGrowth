using System;
using UnityEngine;

namespace TheGrowth.Model.Shapes
{
    /// <summary>
    /// Линия из центра под углом на длину - в обе стороны или в одну (луч): полоса шириной в карту поля, в клетках - в клетку.
    /// Точка входит, если её проекция на направление - в пределах длины (у луча - от 0), а расстояние до оси линии не больше
    /// половины ширины полосы. Концы плоские: дальше длины линия не продолжается. Границы включительно с допуском.
    /// Длина в клетках - число клеток вдоль линии: под 45° N клеток - N диагональных, хотя расстояние до них больше N.
    /// </summary>
    public sealed class LineShape : PrimitiveShape
    {
        /// <param name="angle">Направление в градусах (против часовой стрелки при взгляде сверху, 0° - +X графа).</param>
        /// <param name="length">Длина от центра, не меньше 0.</param>
        /// <param name="isTwoSided">В обе стороны от центра; false - луч.</param>
        public LineShape(float angle, float length, bool isTwoSided, ShapeUnit unit = ShapeUnit.Meters) : base(unit)
        {
            if (length < 0f || float.IsNaN(length))
                throw new ArgumentOutOfRangeException(
                    nameof(length),
                    length,
                    "The length of a line is 0 or more");

            if (float.IsNaN(angle) || float.IsInfinity(angle))
                throw new ArgumentOutOfRangeException(
                    nameof(angle),
                    angle,
                    "The angle of a line is a number of degrees");

            Angle = angle;
            Length = length;
            IsTwoSided = isTwoSided;
        }

        public float Angle { get; }

        public float Length { get; }

        // В обе стороны от центра; false - луч
        public bool IsTwoSided { get; }

        protected override bool Contains(Vector2 point, double lineHalfWidth, double tolerance)
        {
            var (cos, sin) = Direction(Angle);
            var along = point.x * cos + point.y * sin;
            var across = Math.Abs(point.y * cos - point.x * sin);
            var length = Unit == ShapeUnit.Cells
                ? Length / Math.Max(Math.Abs(cos), Math.Abs(sin))
                : Length;
            var from = IsTwoSided ? -length : 0.0;
            return along >= from - tolerance
                && along <= length + tolerance
                && across <= lineHalfWidth + tolerance;
        }

        public override string ToString()
        {
            return $"{(IsTwoSided ? "line" : "ray")} {Angle} {FormatSize(Length, Unit)}";
        }
    }
}
