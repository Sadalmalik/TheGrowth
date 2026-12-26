using System;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Вторая вьюха слота для части его карт, рядом со <see cref="SlotView"/>: пока активна область <see cref="Area"/>, подходящие
    /// карты (<see cref="Accepts"/>) лежат в ней, остальные - во вьюхе слота без фильтра. Порядок в раскладке - по
    /// <see cref="GetRank"/>, у равных - как в слоте. Карта лежит в первой в иерархии вьюхе, которой подходит.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SlotView))]
    public abstract class SlotFilter : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The cards are here only while the camera is in this area")]
        private CameraArea m_Area;

        private SlotView m_View;

        public CameraArea Area => m_Area;

        public SlotView View => m_View != null ? m_View : m_View = GetComponent<SlotView>();

        // Подходящие карты или их порядок изменились
        public event Action Changed;

        public abstract bool Accepts(Entity card);

        // 0 - не выбрана: затемнена и лежит под остальными; больше - выше
        public abstract int GetRank(Entity card);

        // Игрок нажал карту, показанную здесь; принимаются ли клики, проверяет вызывающий
        public abstract void Click(Entity card);

        protected void NotifyChanged()
        {
            Changed?.Invoke();
        }

        // Только тесты
        internal void SetArea(CameraArea area)
        {
            m_Area = area;
        }
    }
}
