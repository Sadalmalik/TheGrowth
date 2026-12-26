using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Инвентарь на экране хаба: свёрнут - стопка рубашками вверх в правом нижнем углу, развёрнут - ряд вдоль кривой от левого
    /// края экрана до места стопки. Слот стоит в середине нижнего края экрана; отступы заданы от краёв, ширину экрана задаёт
    /// <see cref="InventoryHand"/>. Карты с постоянным шагом: помещаются - стоят по середине, нет - ряд сдвигается
    /// (<see cref="Scroll"/>), и карты за концами кривой уходят под нижний край экрана.
    /// </summary>
    public sealed class InventoryLayout : SlotLayout
    {
        // Карта на самом конце кривой видна, несмотря на погрешность
        private const float Epsilon = 0.001f;

        [Header("Deck")]
        [SerializeField]
        [Tooltip("Place of the closed deck, stays visible when the hand is open; its position is calculated")]
        private Transform m_Deck;

        [SerializeField]
        [Tooltip("Center of the deck: x - from the right edge of the screen, y - from the bottom")]
        private Vector2 m_DeckMargin = new Vector2(1.3f, 1.45f);

        [SerializeField]
        [Min(0f)]
        [Tooltip("Maximum height of the deck, however many cards it has")]
        private float m_MaxDeckHeight = 0.4f;

        [Header("Open hand")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("From the left edge of the screen to the center of the first card")]
        private float m_LeftMargin = 1.3f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("From the right edge of the screen to the center of the last card, leaves the place for the deck")]
        private float m_RightMargin = 3.2f;

        [SerializeField]
        [Tooltip("Height of the ends of the curve above the bottom of the screen")]
        private float m_Bottom = 1f;

        [SerializeField]
        [Tooltip("Height of the pivot of the curve above its ends")]
        private float m_Rise = 0.5f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Distance between cards")]
        private float m_Step = 1.3f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Cards beyond the ends of the curve go down by this distance, below the screen")]
        private float m_SinkDepth = 2.6f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Height of every next card above the previous one")]
        private float m_HeightStep = 0.02f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Cards per notch of the mouse wheel")]
        private float m_WheelStep = 2f;

        [Header("Common")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("The last card starts to move not later than this many seconds after the hand opens or closes")]
        private float m_FoldTime = 0.2f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Longest pause in seconds between cards when the hand opens or closes")]
        private float m_MaxFoldInterval = 0.02f;

        [SerializeField]
        private int m_SortingOrder = 100;

        // Середина экрана - начало координат слота
        private float m_HalfWidth;

        private float Length => Mathf.Max(m_Step, 2f * m_HalfWidth - m_LeftMargin - m_RightMargin);

        public override bool IsRow => IsOpen;
        public override bool IsFaceDown => !IsOpen;

        public bool IsOpen { get; set; }

        // Сдвиг ряда вдоль кривой, 0 - видно начало
        public float Scroll { get; set; }

        public float Step => m_Step;
        public float WheelStep => m_WheelStep;
        public Transform Deck => m_Deck;

        // Ширина экрана в координатах слота; false - не изменилась
        public bool SetWidth(float width)
        {
            var halfWidth = width * 0.5f;
            if (Mathf.Approximately(m_HalfWidth, halfWidth))
                return false;

            m_HalfWidth = halfWidth;
            m_Deck.localPosition = new Vector3(halfWidth - m_DeckMargin.x, 0f, m_DeckMargin.y);
            return true;
        }

        // Пауза между картами, когда ряд разворачивается или сворачивается
        public float GetFoldInterval(int count)
        {
            return Mathf.Min(m_FoldTime / Mathf.Max(count, 1), m_MaxFoldInterval);
        }

        // 0 - все карты помещаются
        public float GetMaxScroll(int count)
        {
            return Mathf.Max(0f, (count - 1) * m_Step - Length);
        }

        // Ближайший к текущему сдвиг, при котором карта видна целиком
        public float GetScrollTo(int index, int count)
        {
            var offset = index * m_Step;
            return Mathf.Clamp(ClampScroll(count), offset - Length, offset);
        }

        public bool IsVisible(int index, int count)
        {
            var offset = GetOffset(index, count);
            return offset >= -Epsilon && offset <= Length + Epsilon;
        }

        // Расстояние от начала кривой
        private float GetOffset(int index, int count)
        {
            var maxScroll = GetMaxScroll(count);
            var start = maxScroll > 0f ? -ClampScroll(count) : (Length - (count - 1) * m_Step) * 0.5f;
            return start + index * m_Step;
        }

        // Карт могло стать меньше
        private float ClampScroll(int count)
        {
            return Mathf.Clamp(Scroll, 0f, GetMaxScroll(count));
        }

        public override Pose GetPose(int index, int count, float thickness)
        {
            return IsOpen ? GetRowPose(index, count) : GetDeckPose(index, count, thickness);
        }

        private Pose GetDeckPose(int index, int count, float thickness)
        {
            var step = Mathf.Min(thickness, m_MaxDeckHeight / count);
            return new Pose(m_Deck.localPosition + Vector3.up * (index * step), Quaternion.identity);
        }

        private Pose GetRowPose(int index, int count)
        {
            var length = Length;
            var offset = GetOffset(index, count);
            var inside = Mathf.Clamp(offset, 0f, length);
            var start = new Vector3(m_LeftMargin - m_HalfWidth, 0f, m_Bottom);
            var end = start + Vector3.right * length;
            var pivot = Vector3.Lerp(start, end, 0.5f) + Vector3.forward * m_Rise;
            var pose = CurveLayout.GetCurvePose(start, pivot, end, inside / length);

            var sink = Mathf.Min(Mathf.Abs(offset - inside) / m_Step, 1f) * m_SinkDepth;
            pose.position += Vector3.up * (inside / m_Step * m_HeightStep) + Vector3.back * sink;
            return pose;
        }

        public override int GetSortingOrder(int index)
        {
            return m_SortingOrder + index;
        }
    }
}
