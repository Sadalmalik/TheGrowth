using System;
using TheGrowth.Core.Entities;
using UnityEngine;

namespace TheGrowth.Model.Cards
{
    // Тексты карты для игрока: компонент конфига карты
    [Serializable]
    [ComponentKey("texts")]
    public sealed class CardTextsSettings : ComponentSettings<CardTexts>
    {
        [SerializeField]
        [Tooltip("Title of the card. Empty - the id of the config.")]
        private string m_Title;

        [SerializeField]
        [TextArea(3, 15)]
        private string m_Description;

        public string Title => m_Title;
        public string Description => m_Description;

        public CardTextsSettings()
        {
        }

        // Только тесты
        internal CardTextsSettings(string title, string description)
        {
            m_Title = title;
            m_Description = description;
        }
    }

    // Состояния нет. Компонент у карты необязателен
    public sealed class CardTexts : ComponentBehaviour<CardTextsSettings>
    {
        // Названия нет - ID конфига
        public static string GetTitle(Entity card)
        {
            var title = card.Get<CardTexts>()?.Settings.Title;
            return string.IsNullOrEmpty(title) ? card.Model.Id : title;
        }

        // Описания нет - null или пустая строка
        public static string GetDescription(Entity card)
        {
            return card.Get<CardTexts>()?.Settings.Description;
        }
    }
}
