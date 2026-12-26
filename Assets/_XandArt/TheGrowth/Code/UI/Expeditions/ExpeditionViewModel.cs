using System;
using Cysharp.Threading.Tasks;
using R3;
using TheGrowth.Architecture.MVVM;
using TheGrowth.Model.Expeditions;
using TheGrowth.UI.Root;

namespace TheGrowth.UI.Expeditions
{
    /// <summary>
    /// Интерфейс поля экспедиции: оставшиеся ходы и пропуск хода. Не модальный: поле под ним доступно, отмена открывает
    /// паузу. Событий об этих значениях у модели нет, они сравниваются каждый кадр.
    /// </summary>
    public sealed class ExpeditionViewModel : WindowViewModel
    {
        private readonly ExpeditionSystem m_Expedition;

        public ReadOnlyReactiveProperty<int> TurnsLeft { get; }

        public ReadOnlyReactiveProperty<bool> CanSkipTurn { get; }

        public override bool IsModal => false;

        public ExpeditionViewModel(ExpeditionSystem expedition)
        {
            m_Expedition = expedition ?? throw new ArgumentNullException(nameof(expedition));
            TurnsLeft = Observable
                .EveryValueChanged(expedition, source => source.TurnsLeft)
                .ToReadOnlyReactiveProperty(expedition.TurnsLeft)
                .AddTo(this);
            CanSkipTurn = Observable
                .EveryValueChanged(expedition, source => source.CanAct)
                .ToReadOnlyReactiveProperty(expedition.CanAct)
                .AddTo(this);
        }

        public void SkipTurn()
        {
            if (!IsDisposed)
                m_Expedition.SkipTurn().Forget();
        }

        public override bool Cancel()
        {
            return false;
        }
    }
}
