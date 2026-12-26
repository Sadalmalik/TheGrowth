using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Slots;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Переход между областями сцены для модели: затемнение, под ним - камера текущей области
    /// (<see cref="LocationSystem.Area"/>), появление; ввод карт и камеры закрыт. Прежняя область
    /// перестаёт быть активной (<see cref="LocationAreas.Active"/>) до затемнения, новая становится ею под ним. Выход из локации
    /// отменяет переход.
    /// </summary>
    public sealed class AreaAnimator : SharedObject, IAreaAnimator
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private LocationSystem m_System;

        [Inject]
        private LocationRoot m_Root;

        [Inject]
        private LocationAreas m_Areas;

        [Inject]
        private CardInteraction m_Interaction;

        [Inject]
        private InventoryHand m_Inventory;

        [Inject]
        private InputService m_Input;

        [Inject]
        private IContentRegistry m_Content;

        [Inject]
        private ILifetime m_Lifetime;
#pragma warning restore CS0649

        private bool m_IsPlaying;

        private bool IsShown => m_Areas.Current.Id == m_System.Area;

        public override void Init()
        {
            m_System.Attach(this, m_Areas.Current.Id);
        }

        public bool HasArea(string areaId)
        {
            return m_Areas.Contains(areaId);
        }

        public async UniTask ShowArea()
        {
            if (!m_IsPlaying && IsShown)
                return;

            using var inputBlock = m_Input.Block(this);

            // Скрипт мог начаться, пока игрок держит карту
            m_Interaction.Cancel();
            m_Inventory.Close();

            // Переход начал параллельный скрипт
            var token = m_Lifetime.Token;
            if (m_IsPlaying)
                await UniTask.WaitWhile(() => m_IsPlaying, cancellationToken: token, cancelImmediately: true);

            if (IsShown)
                return;

            m_IsPlaying = true;
            try
            {
                var config = m_Content.GetSingle<LocationViewConfig>();
                using var fade = new ScreenFade(m_Root.transform);
                m_Areas.Leave();
                await fade.Play(0f, 1f, config.FadeOutTime, token);
                m_Areas.SwitchTo(m_System.Area);
                await fade.Play(1f, 0f, config.FadeInTime, token);
            }
            finally
            {
                m_IsPlaying = false;
            }
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            m_System?.Detach(this);
        }
    }
}
