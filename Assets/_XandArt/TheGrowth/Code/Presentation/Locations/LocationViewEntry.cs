using System;
using TheGrowth.Model.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    // Строка LocationViewConfig: что создается при входе в локацию этого типа
    [Serializable]
    public sealed class LocationViewEntry
    {
        [SerializeField]
        private LocationType m_Type;

        [SerializeField]
        private LocationCamera m_Camera;

        [SerializeField]
        [Tooltip("Objects created under the camera; an expedition needs a Slot View of exp/hand here, a hub can have none")]
        private GameObject m_Screen;

        public LocationType Type => m_Type;
        public LocationCamera Camera => m_Camera;

        // null - объектов экрана нет
        public GameObject Screen => m_Screen;

        public LocationViewEntry()
        {
        }

        // Только тесты
        internal LocationViewEntry(LocationType type, LocationCamera camera, GameObject screen = null)
        {
            m_Type = type;
            m_Camera = camera;
            m_Screen = screen;
        }
    }
}
