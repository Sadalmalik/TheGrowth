using System;
using TheGrowth.Core.Entities;
using UnityEngine;

namespace TheGrowth.Presentation.Mechanics
{
    // Вид объекта механики: компонент конфига с префабом, который ставится на связь
    [Serializable]
    [ComponentKey("mechanic_visual")]
    public sealed class MechanicVisualSettings : ComponentSettings<MechanicVisual>
    {
        [SerializeField]
        [Tooltip("Object placed on the link; its Z axis goes along the link")]
        private GameObject m_Prefab;

        public GameObject Prefab => m_Prefab;

        public MechanicVisualSettings()
        {
        }

        // Только тесты
        internal MechanicVisualSettings(GameObject prefab)
        {
            m_Prefab = prefab;
        }
    }

    public sealed class MechanicVisual : ComponentBehaviour<MechanicVisualSettings>
    {
    }
}
