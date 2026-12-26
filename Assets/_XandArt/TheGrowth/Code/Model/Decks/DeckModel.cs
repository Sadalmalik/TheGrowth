using System.Collections.Generic;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using UnityEngine;

namespace TheGrowth.Model.Decks
{
    /// <summary>
    /// Колода экспедиции - конфиг, на который ссылается локация (<c>LocationModel.Deck</c>): строки "карта + количество +
    /// не раскладывать" (<see cref="DeckEntry"/>) и карта-заполнитель. При старте экспедиции колода наполняется картами строк и
    /// раскладывается (<see cref="DealSystem"/>). Создание ассета - <c>DeckPresets</c> в редакторе: заполнитель по умолчанию.
    /// </summary>
    public sealed class DeckModel : ContentAsset
    {
        [SerializeField]
        [ModelKind(EntityKind.Card)]
        [Tooltip("Dealt to the field cells left without cards; None - the cells stay empty")]
        private EntityModel m_FillerCard;

        [SerializeField]
        private List<DeckEntry> m_Entries = new List<DeckEntry>();

        public EntityModel FillerCard => m_FillerCard;
        public IReadOnlyList<DeckEntry> Entries => EntryList;

        // Только редактор и тесты
        internal List<DeckEntry> EntryList => m_Entries ??= new List<DeckEntry>();

        // Только редактор и тесты
        internal void SetFillerCard(EntityModel model)
        {
            m_FillerCard = model;
        }
    }
}
