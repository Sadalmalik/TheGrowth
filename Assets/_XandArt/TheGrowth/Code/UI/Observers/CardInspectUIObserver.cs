using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.MVVM;
using TheGrowth.Model.Cards;
using TheGrowth.UI.Cards;
using TheGrowth.UI.Root;

namespace TheGrowth.UI.Observers
{
    // Окно осмотра карты (область сессии): открыто, пока карту осматривают
    public sealed class CardInspectUIObserver : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private UIRootViewModel m_Root;

        [Inject]
        private CardInspection m_Inspection;
#pragma warning restore CS0649

        public override void Init()
        {
            m_Inspection.Changed += HandleChanged;
        }

        private void HandleChanged()
        {
            if (m_Inspection.Card != null)
                m_Root.CardInspect.Open(new CardInspectViewModel(m_Inspection));
            else
                m_Root.CardInspect.Close();
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            if (m_Inspection == null)
                return;

            m_Inspection.Changed -= HandleChanged;
            m_Root.CardInspect.Close();
        }
    }
}
