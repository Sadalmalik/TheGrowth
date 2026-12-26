using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    // Стопка: каждая следующая карта выше на толщину
    public sealed class StackLayout : SlotLayout
    {
        [SerializeField]
        [Min(0f)]
        [Tooltip("Height of the lowest card above the slot")]
        private float m_Offset = 0.03f;

        public override Pose GetPose(int index, int count, float thickness)
        {
            return new Pose(Vector3.up * (m_Offset + index * thickness), Quaternion.identity);
        }
    }
}
