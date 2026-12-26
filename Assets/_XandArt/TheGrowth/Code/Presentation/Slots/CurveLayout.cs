using TheGrowth.Architecture.Utils;
using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Веер вдоль кривой Безье в плоскости XZ слота: карты - от середины кривой с одинаковым шагом, повёрнуты по касательной,
    /// следующая - поверх предыдущей.
    /// </summary>
    public sealed class CurveLayout : SlotLayout
    {
        [SerializeField]
        private Vector3 m_Start = new Vector3(-3f, 0f, 0f);

        [SerializeField]
        private Vector3 m_Pivot = new Vector3(0f, 0f, 1f);

        [SerializeField]
        private Vector3 m_End = new Vector3(3f, 0f, 0f);

        [SerializeField]
        [Range(0.01f, 1f)]
        [Tooltip("Largest step between cards as a part of the curve; more cards stand closer")]
        private float m_MaxStep = 0.25f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Height of every next card above the previous one")]
        private float m_HeightStep = 0.02f;

        [SerializeField]
        private int m_SortingOrder = 100;

        public override bool IsRow => true;

        public override Pose GetPose(int index, int count, float thickness)
        {
            var step = count > 1 ? Mathf.Min(m_MaxStep, 1f / (count - 1)) : 0f;
            var t = 0.5f + (index - (count - 1) * 0.5f) * step;
            var pose = GetCurvePose(m_Start, m_Pivot, m_End, t);
            pose.position += Vector3.up * (index * m_HeightStep);
            return pose;
        }

        // Точка кривой, верх карты - поперек нее
        internal static Pose GetCurvePose(Vector3 start, Vector3 pivot, Vector3 end, float t)
        {
            var position = BezierUtils.EvaluateQuadratic(start, end, pivot, t);
            var tangent = Vector3.Lerp(pivot - start, end - pivot, t);
            tangent.y = 0f;
            var forward = Vector3.Cross(tangent, Vector3.up);
            return new Pose(position, Quaternion.LookRotation(forward, Vector3.up));
        }

        public override int GetSortingOrder(int index)
        {
            return m_SortingOrder + index;
        }

        private void OnDrawGizmosSelected()
        {
            const int Segments = 16;
            Gizmos.matrix = transform.localToWorldMatrix;
            for (var i = 0; i < Segments; i++)
            {
                Gizmos.DrawLine(
                    BezierUtils.EvaluateQuadratic(m_Start, m_End, m_Pivot, (float)i / Segments),
                    BezierUtils.EvaluateQuadratic(m_Start, m_End, m_Pivot, (i + 1f) / Segments));
            }
        }
    }
}
