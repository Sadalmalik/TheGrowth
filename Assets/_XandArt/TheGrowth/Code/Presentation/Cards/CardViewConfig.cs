using System;
using TheGrowth.Core.Content;
using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Общие настройки вьюх карт: префаб, фон лица по умолчанию. В проекте ровно один (проверяет валидатор контента), лежит
    /// в <c>Content/Cards/</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Card View Config", fileName = "CardViewConfig")]
    public sealed class CardViewConfig : ContentAsset
    {
        [SerializeField]
        [Tooltip("Common card view prefab.")]
        private CardView m_Prefab;

        [SerializeField]
        [Tooltip("Lower layer of the face for cards without their own background.")]
        private Sprite m_DefaultBackground;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Step between cards of a stack.")]
        private float m_Thickness = 0.04f;

        [SerializeField]
        private CardAnimationSet m_Animations;

        public CardView Prefab => m_Prefab;
        public Sprite DefaultBackground => m_DefaultBackground;
        public float Thickness => m_Thickness;
        public CardAnimationSet Animations => m_Animations;

        public static CardViewConfig Get(IContentRegistry content)
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));

            var configs = content.GetAll<CardViewConfig>();
            return configs.Count > 0 && configs[0] != null
                ? configs[0]
                : throw new InvalidOperationException($"No {nameof(CardViewConfig)} in the content registry");
        }

        // Только тесты
        internal void Set(CardView prefab, CardAnimationSet animations = null, Sprite defaultBackground = null)
        {
            m_Prefab = prefab;
            m_Animations = animations;
            m_DefaultBackground = defaultBackground;
        }
    }
}
