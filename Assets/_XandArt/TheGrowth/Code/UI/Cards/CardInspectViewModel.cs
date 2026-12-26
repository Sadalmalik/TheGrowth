using System;
using TheGrowth.Model.Cards;
using TheGrowth.UI.Root;

namespace TheGrowth.UI.Cards
{
    /// <summary>
    /// Название и описание осматриваемой карты. Не модальное: ввод блокирует сцена, она же вращает карту. Отмена заканчивает
    /// осмотр, окно закроет наблюдатель.
    /// </summary>
    public sealed class CardInspectViewModel : WindowViewModel
    {
        private readonly CardInspection m_Inspection;

        public string Title { get; }

        public string Description { get; }

        public override bool IsModal => false;

        public CardInspectViewModel(CardInspection inspection)
        {
            m_Inspection = inspection ?? throw new ArgumentNullException(nameof(inspection));
            Title = CardTexts.GetTitle(inspection.Card);
            Description = CardTexts.GetDescription(inspection.Card);
        }

        public override bool Cancel()
        {
            m_Inspection.Close();
            return true;
        }
    }
}
