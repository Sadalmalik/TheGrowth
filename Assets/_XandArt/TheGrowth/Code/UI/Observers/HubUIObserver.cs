using System;
using R3;
using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.MVVM;
using TheGrowth.Model.Locations;
using TheGrowth.UI.Flow;
using TheGrowth.UI.Hub;
using TheGrowth.UI.Root;

namespace TheGrowth.UI.Observers
{
    // Интерфейс хаба (область сессии): открыт, пока игра в хабе
    public sealed class HubUIObserver : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private UIRootViewModel m_Root;

        [Inject]
        private UIManager m_UI;

        [Inject]
        private IUIFlow m_Flow;

        [Inject]
        private SceneCancel m_Scene;
#pragma warning restore CS0649

        private IDisposable m_StateSubscription;

        public override void Init()
        {
            m_StateSubscription = m_Flow.State.Subscribe(this, static (state, observer) => observer.HandleState(state));
        }

        private void HandleState(UIFlowState state)
        {
            if (state == UIFlowState.Hub)
                m_Root.Hub.Open(new HubViewModel(m_UI, m_Scene));
            else
                m_Root.Hub.Close();
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            if (m_StateSubscription == null)
                return;

            m_StateSubscription.Dispose();
            m_Root.Hub.Close();
        }
    }
}
