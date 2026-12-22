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

        private SlotLayout m_Layout;

        public string SlotId => m_SlotId;

        public SlotLayout Layout => m_Layout != null ? m_Layout : m_Layout = GetComponent<SlotLayout>();

        // Только для слота, созданного кодом
        internal void Initialize(string slotId)
        {
            m_SlotId = slotId;
            name = slotId;
        }
    }
}
