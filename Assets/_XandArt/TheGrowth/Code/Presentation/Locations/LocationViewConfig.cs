using System;
using System.Collections.Generic;
using TheGrowth.Core.Content;
using TheGrowth.Model.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Префабы камеры и объектов экрана по типу локации, создаёт их <see cref="LocationViewSpawner"/>. В проекте ровно один,
    /// с камерой для каждого типа (проверяет валидатор контента), лежит в <c>Content/Locations/</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Location View Config", fileName = "LocationViewConfig")]
    public sealed class LocationViewConfig : ContentAsset
    {
        [SerializeField]
        private List<LocationViewEntry> m_Entries = new List<LocationViewEntry>();

        public IReadOnlyList<LocationViewEntry> Entries => m_Entries;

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
    }
}
