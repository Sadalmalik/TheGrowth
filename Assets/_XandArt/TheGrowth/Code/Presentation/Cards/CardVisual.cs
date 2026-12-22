using System;
using TheGrowth.Core.Entities;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Вид карты: компонент конфига карты. Лицо из слоёв (фон, картинка, рамка), тексты, переменная для числа, свой префаб
    /// вьюхи для уникальных карт. Компонента нет - карта показывается заглушкой с ID (<see cref="CardView"/>).
    /// </summary>
    [Serializable]
    [ComponentKey("visual")]
    public sealed class CardVisualSettings : ComponentSettings<CardVisual>
    {
        [SerializeField]
        [Tooltip("Title of the card. Empty - the id of the config.")]
        private string m_Title;

        [SerializeField]
        [TextArea(3, 15)]
        private string m_Description;

        [SerializeField]
        [Tooltip("Lower layer of the face. Empty - the default background of the card view config.")]
        private Sprite m_Background;

        [SerializeField]
        [Tooltip("Middle layer of the face.")]
        private Sprite m_Picture;

        [SerializeField]
        [Tooltip("Upper layer of the face.")]
        private Sprite m_Frame;

        [SerializeField]
        [Tooltip("Card variable shown as the number on the card. Empty - no number.")]
        private string m_NumberVariable;

        [SerializeField]
        [Tooltip("Own view prefab of a unique card. Empty - the common prefab of the card view config.")]
        private CardView m_Prefab;

        public string Title => m_Title;
        public string Description => m_Description;
        public Sprite Background => m_Background;
        public Sprite Picture => m_Picture;
        public Sprite Frame => m_Frame;
        public string NumberVariable => m_NumberVariable;
        public CardView Prefab => m_Prefab;

        public CardVisualSettings()
        {
        }

        // Только тесты
        internal CardVisualSettings(
            Sprite background,
            Sprite picture,
            Sprite frame,
            string numberVariable = null,
            CardView prefab = null)
        {
            m_Background = background;
            m_Picture = picture;
            m_Frame = frame;
            m_NumberVariable = numberVariable;
            m_Prefab = prefab;
        }
    }

    // Состояния нет, вьюха читает только настройки
    public sealed class CardVisual : ComponentBehaviour<CardVisualSettings>
    {
    }
}
