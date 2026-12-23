using System;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Вид карты: компонент конфига карты. Лицо из слоёв (фон, картинка, рамка), переменная для числа, свой префаб
    /// вьюхи для уникальных карт. Компонента нет - карта показывается заглушкой с ID (<see cref="CardView"/>).
    /// </summary>
    [Serializable]
    [ComponentKey("visual")]
    public sealed class CardVisualSettings : ComponentSettings<CardVisual>
    {
        [SerializeField]
        [Tooltip("Lower layer of the face. Empty - the default background of the card view config.")]
        private Sprite m_Background;

        [SerializeField]
        [Tooltip("The background is a space behind the card: it shifts with the angle of view.")]
        private bool m_ShowAsWindow;

        [SerializeField]
        [Tooltip("Middle layer of the face.")]
        private Sprite m_Picture;

        [SerializeField]
        [Tooltip("The picture is drawn over the frame and may stick out of the card.")]
        private bool m_ShowPictureOverFrame;

        [SerializeField]
        [Tooltip("Upper layer of the face.")]
        private Sprite m_Frame;

        [SerializeField]
        [VariableName(VariableScope.Card)]
        [Tooltip("Card variable shown as the number on the card. Empty - no number.")]
        private string m_NumberVariable;

        [SerializeField]
        [Tooltip("Own view prefab of a unique card. Empty - the common prefab of the card view config.")]
        private CardView m_Prefab;

        public Sprite Background => m_Background;
        public bool ShowAsWindow => m_ShowAsWindow;
        public Sprite Picture => m_Picture;
        public bool ShowPictureOverFrame => m_ShowPictureOverFrame;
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
            CardView prefab = null,
            bool showAsWindow = false,
            bool showPictureOverFrame = false)
        {
            m_Background = background;
            m_Picture = picture;
            m_Frame = frame;
            m_NumberVariable = numberVariable;
            m_Prefab = prefab;
            m_ShowAsWindow = showAsWindow;
            m_ShowPictureOverFrame = showPictureOverFrame;
        }
    }

    // Состояния нет, вьюха читает только настройки
    public sealed class CardVisual : ComponentBehaviour<CardVisualSettings>
    {
    }
}
