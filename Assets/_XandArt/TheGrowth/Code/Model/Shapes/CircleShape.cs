using System;
using UnityEngine;

namespace TheGrowth.Model.Shapes
{
    // Круг: точки не дальше радиуса от центра (граница включительно)
    public sealed class CircleShape : PrimitiveShape
    {
        /// <param name="radius">Не меньше 0; иначе <see cref="ArgumentOutOfRangeException"/>.</param>
        public CircleShape(float radius, ShapeUnit unit = ShapeUnit.Meters) : base(unit)
        {
            if (radius < 0f || float.IsNaN(radius))
                throw new ArgumentOutOfRangeException(
                    nameof(radius),
                    radius,
                    "The radius of a circle is 0 or more");

            Radius = radius;
        }

        public float Radius { get; }

        protected override bool Contains(Vector2 point, double lineHalfWidth, double tolerance)
        {
            double x = point.x;
            double y = point.y;
            var limit = Radius + tolerance;
            return x * x + y * y <= limit * limit;
        }

        public override string ToString()
        {
            return $"circle {FormatSize(Radius, Unit)}";
        }
    }
}
