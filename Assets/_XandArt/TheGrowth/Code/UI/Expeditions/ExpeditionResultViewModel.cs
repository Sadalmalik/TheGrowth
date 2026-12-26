using System;
using TheGrowth.Model.Expeditions;
using TheGrowth.UI.Flow;
using TheGrowth.UI.Root;
using TheGrowth.UI.Texts;

namespace TheGrowth.UI.Expeditions
{
    // Экран итогов экспедиции: победа или поражение, затем скрипт конца экспедиции и хаб. Отмена его не закрывает
    public sealed class ExpeditionResultViewModel : WindowViewModel
    {
        private readonly IUIFlow m_Flow;

        public bool IsVictory { get; }

        public string Title => UITexts.Get(IsVictory ? UITexts.ExpeditionVictory : UITexts.ExpeditionDefeat);

        public ExpeditionResultViewModel(ExpeditionResult result, IUIFlow flow)
        {
            IsVictory = result == ExpeditionResult.Victory;
            m_Flow = flow ?? throw new ArgumentNullException(nameof(flow));
        }

        // Окно закроет наблюдатель, когда игра уйдет из локации
        public void Continue()
        {
            if (!IsDisposed)
                m_Flow.LeaveExpedition();
        }

        public override bool Cancel()
        {
            return false;
        }
    }
}
