using System;
using UnityEngine;

namespace TheGrowth.Model.Shapes
{
    // Ромб с диагоналями вдоль осей графа: |x| + |z| не больше размера (граница включительно)
    public sealed class RhombusShape : PrimitiveShape
    {
        public float Size { get; }

        /// <param name="size">От центра до угла, не меньше 0.</param>
        public RhombusShape(float size, ShapeUnit unit = ShapeUnit.Meters) : base(unit)
        {
            if (size < 0f || float.IsNaN(size))
                throw new ArgumentOutOfRangeException(nameof(size), size, "The size of a rhombus is 0 or more");

            Size = size;
        }

        protected override bool Contains(Vector2 point, double lineHalfWidth, double tolerance)
        {
            return Math.Abs((double)point.x) + Math.Abs((double)point.y) <= Size + tolerance;
        }

        public override string ToString()
        {
            return $"rhombus {FormatSize(Size, Unit)}";
        }
    }
}
