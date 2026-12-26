using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Место слота модели на сцене: ID слота (<c>SlotIds</c>) и раскладка. Служебные слоты стоят в сцене и на камере, клетки
    /// поля и связи создаёт <see cref="FieldView"/>. Карты в слот кладёт <see cref="SlotPresenter"/> дочерними объектами.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SlotLayout))]
    public sealed class SlotView : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Id of the model slot, for example exp/deck")]
        private string m_SlotId;

        [SerializeField]
        [Tooltip("Shown while the dragged card can be placed here")]
        private GameObject m_Highlight;

        private SlotLayout m_Layout;

        public string SlotId => m_SlotId;

        public SlotLayout Layout => m_Layout != null ? m_Layout : m_Layout = GetComponent<SlotLayout>();

        public bool IsHighlighted { get; private set; }

        public void SetHighlighted(bool isHighlighted)
        {
            IsHighlighted = isHighlighted;
            if (m_Highlight != null)
                m_Highlight.SetActive(isHighlighted);
        }

        // Луч попадает в прямоугольник size вокруг слота; distance - от точки попадания до центра
        public bool TryGetDistance(Ray ray, Vector2 size, out float distance)
        {
            return TryGetDistance(transform, ray, size, out distance);
        }

        internal static bool TryGetDistance(Transform place, Ray ray, Vector2 size, out float distance)
        {
            distance = 0f;
            if (!new Plane(place.up, place.position).Raycast(ray, out float enter))
                return false;

            var point = place.InverseTransformPoint(ray.GetPoint(enter));
            distance = new Vector2(point.x, point.z).magnitude;
            return Mathf.Abs(point.x) <= size.x * 0.5f && Mathf.Abs(point.z) <= size.y * 0.5f;
        }

        // Только для слота, созданного кодом
        internal void Initialize(string slotId)
        {
            m_SlotId = slotId;
            name = slotId;
        }
    }
}
