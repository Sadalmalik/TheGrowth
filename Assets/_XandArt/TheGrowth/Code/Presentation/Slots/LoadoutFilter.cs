using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Heroes;
using TheGrowth.Presentation.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Slots
{
    /// <summary>
    /// Карты инвентаря на экране старта экспедиции (<see cref="LoadoutSystem"/>): герои или способности, подходящие выбранному
    /// герою. Выбранные - сверху, способности - в порядке руки. Клик выбирает карту.
    /// </summary>
    public sealed class LoadoutFilter : SlotFilter, ILocationBehaviour
    {
        [SerializeField]
        private LoadoutRole m_Role;

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private LoadoutSystem m_Loadout;
#pragma warning restore CS0649

        public void OnLocationInit()
        {
            m_Loadout.Changed += NotifyChanged;
        }

        public void OnLocationDispose()
        {
            m_Loadout.Changed -= NotifyChanged;
        }

        public override bool Accepts(Entity card)
        {
            return m_Role == LoadoutRole.Hero
                ? HeroRules.CanBeHero(card.Model, out _)
                : HeroRules.CanBeInHand(card.Model, m_Loadout.Hero?.Model, out _);
        }

        public override int GetRank(Entity card)
        {
            if (card == m_Loadout.Hero)
                return 1;

            var hand = m_Loadout.Hand;
            for (var i = 0; i < hand.Count; i++)
            {
                if (hand[i] == card)
                    return i + 1;
            }

            return 0;
        }

        public override void Click(Entity card)
        {
            if (m_Role == LoadoutRole.Hero)
                m_Loadout.PickHero(card);
            else
                m_Loadout.PickAbility(card);
        }

        // Только тесты
        internal void SetRole(LoadoutRole role)
        {
            m_Role = role;
        }
    }
}
