using System;
using System.Threading;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Saves;
using UnityEngine;

namespace TheGrowth.Model.Locations
{
    /// <summary>
    /// Текущая локация сессии и последний хаб (секция <c>locations</c>). Текущую локацию сообщает <c>GameFlow</c> при входе
    /// (<see cref="Enter"/>); вход в хаб запоминает его как <see cref="LastHub"/> - в него возвращается выход из экспедиции.
    /// Сцены система не знает. Локации из сейва нет в контенте (удалена или ID изменён после обновления игры) -
    /// предупреждение и null: <c>GameFlow</c> после загрузки входит в стартовую локацию, остальное состояние сейва
    /// сохраняется.
    /// </summary>
    public sealed class LocationSystem : SaveableSystem<LocationSave>
    {
        public const string Key = "locations";

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        public override string SaveKey
            => Key;

        // Локация, в которую вошла сессия; null - еще не входила или локации из сейва нет в контенте
        public LocationModel Current { get; private set; }

        /// <summary>
        /// Последний хаб, в который входила сессия (<see cref="LocationType.Hub"/>): хаб, из которого стартовала экспедиция;
        /// null - сессия ещё не входила в хаб или его нет в контенте.
        /// </summary>
        public LocationModel LastHub { get; private set; }

        // Токен области загруженной локации: ее выгрузка останавливает хуки карт и ход экспедиции; без области не отменяется
        public CancellationToken Scope { get; private set; }

        internal void SetScope(CancellationToken scope)
        {
            Scope = scope;
        }

        // Вход в локацию; хаб становится LastHub
        public void Enter(LocationModel location)
        {
            if (location == null)
                throw new ArgumentNullException(nameof(location));

            Current = location;
            if (location.Type == LocationType.Hub)
                LastHub = location;
        }

        protected override LocationSave Write()
        {
            return new LocationSave
            {
                Current = Current != null ? Current.Id : null,
                LastHub = LastHub != null ? LastHub.Id : null,
            };
        }

        protected override void Read(LocationSave save)
        {
            Current = Find(save.Current);
            LastHub = Find(save.LastHub);
        }

        protected override void ReadDefaults()
        {
            Current = null;
            LastHub = null;
        }

        private LocationModel Find(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;

            if (m_Content.TryGet<LocationModel>(id, out var location))
                return location;

            Debug.LogWarning($"[Saves] Location '{id}' from the save is not in the content");
            return null;
        }
    }
}
