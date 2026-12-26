using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Saves;
using UnityEngine;

namespace TheGrowth.Model.Locations
{
    /// <summary>
    /// Локации, открытые для экспедиции (секция <c>open_locations</c>): какие предлагает экран старта. Список меняют скрипты -
    /// <c>open location</c>, <c>close location</c>; в новой игре он пуст. Старт экспедиции список не проверяет. В сейве - ID;
    /// локации из сейва нет в контенте или она уже не экспедиция - предупреждение, остальные
    /// восстанавливаются в прежнем порядке.
    /// </summary>
    public sealed class OpenLocationsSystem : SaveableSystem<OpenLocationsSave>
    {
        public const string Key = "open_locations";

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        private readonly List<LocationModel> m_Locations = new List<LocationModel>();

        public override string SaveKey => Key;

        // В порядке открытия, без повторов
        public IReadOnlyList<LocationModel> Locations => m_Locations;

        // Локацию открыли или закрыли; при загрузке - нет
        public event Action Changed;

        // В конец списка; уже открытая остается на своем месте
        public void Open(LocationModel location)
        {
            if (location == null)
                throw new ArgumentNullException(nameof(location));

            if (location.Type != LocationType.Expedition)
                throw new ArgumentException($"{location} is not an expedition", nameof(location));

            if (m_Locations.Contains(location))
                return;

            m_Locations.Add(location);
            Changed?.Invoke();
        }

        public void Close(LocationModel location)
        {
            if (m_Locations.Remove(location))
                Changed?.Invoke();
        }

        protected override OpenLocationsSave Write()
        {
            return new OpenLocationsSave { Locations = m_Locations.Select(location => location.Id).ToList() };
        }

        protected override void Read(OpenLocationsSave save)
        {
            m_Locations.Clear();
            foreach (var id in save.Locations)
            {
                if (!m_Content.TryGet<LocationModel>(id, out LocationModel location))
                    Debug.LogWarning($"[Saves] Open location '{id}' from the save is not in the content");
                else if (location.Type != LocationType.Expedition)
                    Debug.LogWarning($"[Saves] Open location '{id}' from the save is not an expedition");
                else
                    m_Locations.Add(location);
            }
        }

        protected override void ReadDefaults()
        {
            m_Locations.Clear();
        }
    }
}
