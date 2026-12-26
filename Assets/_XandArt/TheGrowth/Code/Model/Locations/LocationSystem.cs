using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Saves;
using UnityEngine;

namespace TheGrowth.Model.Locations
{
    /// <summary>
    /// Текущая локация сессии, её область и последний хаб (секция <c>locations</c>). Текущую локацию сообщает
    /// <c>GameFlow</c> при входе (<see cref="Enter"/>); вход в хаб запоминает его как <see cref="LastHub"/> - в него
    /// возвращается выход из экспедиции.
    /// Сцены система не знает. Локации из сейва нет в контенте (удалена или ID изменён после обновления игры) -
    /// предупреждение и null: <c>GameFlow</c> после загрузки входит в стартовую локацию, остальное состояние сейва
    /// сохраняется.
    /// <para>Область (<see cref="Area"/>) - комната или экран внутри сцены локации. Переход показывает сцена
    /// (<see cref="IAreaAnimator"/>), она же знает имена; без сцены (тесты) - любое имя и без ожидания.</para>
    /// </summary>
    public sealed class LocationSystem : SaveableSystem<LocationSave>
    {
        public const string Key = "locations";

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private IContentRegistry m_Content;
#pragma warning restore CS0649

        private IAreaAnimator m_Animator;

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

        // Имя текущей области, во время перехода - его цель; пусто - стартовая. При входе в локацию его задает сцена
        public string Area { get; private set; }

        internal void SetScope(CancellationToken scope)
        {
            Scope = scope;
        }

        // Вход в локацию; хаб становится LastHub, область другой локации - стартовая
        public void Enter(LocationModel location)
        {
            if (location == null)
                throw new ArgumentNullException(nameof(location));

            if (location != Current)
                Area = null;

            Current = location;
            if (location.Type == LocationType.Hub)
                LastHub = location;
        }

        // areaId - область, которую показывает сцена
        public void Attach(IAreaAnimator animator, string areaId)
        {
            if (m_Animator != null)
                throw new InvalidOperationException("Another area animator is attached");

            m_Animator = animator ?? throw new ArgumentNullException(nameof(animator));
            Area = areaId;
        }

        public void Detach(IAreaAnimator animator)
        {
            if (m_Animator == animator)
                m_Animator = null;
        }

        public bool HasArea(string areaId)
        {
            return !string.IsNullOrEmpty(areaId) && (m_Animator == null || m_Animator.HasArea(areaId));
        }

        // Завершено в конце перехода, в том числе уже начатого; сцена закрыта раньше - OperationCanceledException
        public async UniTask EnterArea(string areaId)
        {
            Area = areaId;
            var animator = m_Animator;
            if (animator == null)
                return;

            await animator.ShowArea();
            if (m_Animator != animator)
                throw new OperationCanceledException("The area animator is detached");
        }

        protected override LocationSave Write()
        {
            return new LocationSave
            {
                Current = Current != null ? Current.Id : null,
                LastHub = LastHub != null ? LastHub.Id : null,
                Area = Area,
            };
        }

        protected override void Read(LocationSave save)
        {
            Current = Find(save.Current);
            LastHub = Find(save.LastHub);
            Area = save.Area;
        }

        protected override void ReadDefaults()
        {
            Current = null;
            LastHub = null;
            Area = null;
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
