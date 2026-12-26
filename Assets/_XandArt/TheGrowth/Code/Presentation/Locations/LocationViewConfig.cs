using System;
using System.Collections.Generic;
using TheGrowth.Core.Content;
using TheGrowth.Model.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Префабы камеры и объектов экрана по типу локации, создаёт их <see cref="LocationAreas"/>, и переход между областями. В
    /// проекте ровно один, с камерой для каждого типа (проверяет валидатор контента), лежит в <c>Content/Locations/</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Location View Config", fileName = "LocationViewConfig")]
    public sealed class LocationViewConfig : ContentAsset
    {
        [SerializeField]
        private List<LocationViewEntry> m_Entries = new List<LocationViewEntry>();

        [Header("Area transition")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds to the black screen before the camera of another area")]
        private float m_FadeOutTime = 0.3f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds from the black screen to the new area")]
        private float m_FadeInTime = 0.3f;

        public IReadOnlyList<LocationViewEntry> Entries => m_Entries;
        public float FadeOutTime => m_FadeOutTime;
        public float FadeInTime => m_FadeInTime;

        // Нет строки этого типа или камеры в ней - InvalidOperationException
        public LocationViewEntry GetEntry(LocationType type)
        {
            foreach (var entry in m_Entries)
            {
                if (entry.Type == type && entry.Camera != null)
                    return entry;
            }

            throw new InvalidOperationException($"{nameof(LocationViewConfig)} '{Id}': no camera prefab for {type} locations");
        }

        // Только тесты
        internal void Set(params LocationViewEntry[] entries)
        {
            m_Entries = new List<LocationViewEntry>(entries);
        }

        // Только тесты
        internal void SetFade(float outTime, float inTime)
        {
            m_FadeOutTime = outTime;
            m_FadeInTime = inTime;
        }
    }
}
