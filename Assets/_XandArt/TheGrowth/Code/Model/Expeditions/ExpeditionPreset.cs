using System.Collections.Generic;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using UnityEngine;

namespace TheGrowth.Model.Expeditions
{
    /// <summary>
    /// Пресет экспедиции - герой и карты руки для Play из сцены экспедиции ("Run as game"). Пресеты локации перечислены в
    /// <see cref="LocationModel.Presets"/>, первый - по умолчанию. Какие карты не попадут в руку - <see cref="CheckHand"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Expedition Preset", fileName = "ExpeditionPreset")]
    public sealed class ExpeditionPreset : ContentAsset
    {
        [SerializeField]
        [ModelKind(EntityKind.Card)]
        [Tooltip("Hero card: created in the inventory and selected for the expedition")]
        private EntityModel m_Hero;

        [SerializeField]
        [ModelKind(EntityKind.Card)]
        [Tooltip("Ability cards: created in the inventory and selected into the hand, in this order")]
        private List<EntityModel> m_Hand = new List<EntityModel>();

        public EntityModel Hero => m_Hero;
        public IReadOnlyList<EntityModel> Hand => m_Hand;

        /// <summary>
        /// Карты по порядку занимают позиции руки ёмкостью <paramref name="capacity"/> (0 - без ограничения); не попавшая в руку
        /// позицию не занимает. Результат - причина для каждой карты <see cref="Hand"/>, null - карта в руке. Ёмкость инвентаря,
        /// в котором карты создаются, не учитывается.
        /// </summary>
        public string[] CheckHand(int capacity)
        {
            var reasons = new string[m_Hand.Count];
            var index = 0;
            for (var i = 0; i < m_Hand.Count; i++)
            {
                if (HeroRules.CanBeInHand(m_Hand[i], m_Hero, out reasons[i])
                    && LoadoutSystem.IsInHand(index, capacity, out reasons[i]))
                    index++;
            }

            return reasons;
        }

        // Только тесты
        internal void Set(EntityModel hero, params EntityModel[] hand)
        {
            m_Hero = hero;
            m_Hand = new List<EntityModel>(hand);
        }
    }
}
