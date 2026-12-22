using TheGrowth.Architecture.Utils;
using UnityEngine;

namespace TheGrowth.Architecture.ProceduralAnim
{
    // Опорные точки - в тех же координатах, что и концы
    public readonly struct MotionPath
    {
        private readonly PositionCurveType m_Type;

        public Vector3 Start { get; }

        public Vector3 End { get; }

        public Vector3 Pivot1 { get; }

        public Vector3 Pivot2 { get; }

        private MotionPath(
            PositionCurveType type,
            Vector3 start,
            Vector3 end,
            Vector3 pivot1,
            Vector3 pivot2)
        {
            m_Type = type;
            Start = start;
            End = end;
            Pivot1 = pivot1;
            Pivot2 = pivot2;
        }

        public static MotionPath Linear(Vector3 start, Vector3 end)
        {
            return new MotionPath(PositionCurveType.Linear, start, end, start, end);
        }

        public static MotionPath Quadratic(Vector3 start, Vector3 end, Vector3 pivot)
        {
            return new MotionPath(PositionCurveType.Quadratic, start, end, pivot, pivot);
        }

        public static MotionPath Cubic(Vector3 start, Vector3 end, Vector3 pivot1, Vector3 pivot2)
        {
            return new MotionPath(PositionCurveType.Cubic, start, end, pivot1, pivot2);
        }

        public Vector3 Evaluate(float t)
        {
            return m_Type switch
            {
                PositionCurveType.Quadratic => BezierUtils.EvaluateQuadratic(Start, End, Pivot1, t),
                PositionCurveType.Cubic => BezierUtils.EvaluateCubic(Start, End, Pivot1, Pivot2, t),
                _ => BezierUtils.EvaluateLinear(Start, End, t),
            };
        }
    }
}
