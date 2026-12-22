using System;
using R3;
using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.MVVM;
using TheGrowth.Model.Expeditions;
using TheGrowth.UI.Expeditions;
using TheGrowth.UI.Flow;
using TheGrowth.UI.Root;

namespace TheGrowth.UI.Observers
{
    /// <summary>
    /// Окна экспедиции (область сессии): карты розданы или экспедиция загружена - открыт интерфейс поля, экспедиция
    /// закончилась - его сменяет экран итогов; загружен сейв с неподтверждённым итогом
    /// (<see cref="ExpeditionSystem.PendingEnd"/>) - снова экран итогов. Выход из локации закрывает оба.
    /// </summary>
    public sealed class ExpeditionUIObserver : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private UIRootViewModel m_Root;

        [Inject]
        private IUIFlow m_Flow;

        [Inject]
        private ExpeditionSystem m_Expedition;
#pragma warning restore CS0649

        private IDisposable m_StateSubscription;

        public override void Init()
        {
            m_Expedition.Started += OpenField;
            m_Expedition.Ended += HandleEnded;
            m_StateSubscription = m_Flow.State.Subscribe(this, static (state, observer) => observer.HandleState(state));
        }

        private void HandleState(UIFlowState state)
        {
            if (state != UIFlowState.Expedition)
                CloseWindows();
            else if (m_Expedition.IsActive)
                OpenField();
            else if (m_Expedition.PendingEnd is { } ended)
                OpenResult(ended);
        }

        private void OpenField()
        {
            // Экспедиция без сцены (тесты, команды отладки) окон не показывает
            if (m_Flow.State.CurrentValue == UIFlowState.Expedition)
                m_Root.Expedition.Open(new ExpeditionViewModel(m_Expedition));
        }

        private void HandleEnded(ExpeditionEnded ended)
        {
            if (m_Flow.State.CurrentValue != UIFlowState.Expedition)
                return;

            m_Root.Expedition.Close();
            OpenResult(ended);
        }

        private void OpenResult(ExpeditionEnded ended)
        {
            m_Root.ExpeditionResult.Open(new ExpeditionResultViewModel(ended.Result, m_Flow));
        }

        private void CloseWindows()
        {
            m_Root.Expedition.Close();
            m_Root.ExpeditionResult.Close();
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            if (m_StateSubscription == null)
                return;

            m_StateSubscription.Dispose();
            m_Expedition.Started -= OpenField;
            m_Expedition.Ended -= HandleEnded;
            CloseWindows();
        }
    }
}
