using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.Model;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using UnityEngine;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Отладочная экспедиция (Play из сцены экспедиции, <see cref="NewGameRequest"/>): отладочный герой и способности
    /// <see cref="GameConfig"/> создаются в инвентаре новой сессии и выбираются для экспедиции. Пресет шага сюжета
    /// (<c>StoryStep</c>, E09) займёт то же место — между созданием сессии и входом в локацию.
    /// </summary>
    public sealed class DebugExpeditionSetup
    {
        private readonly GameConfig m_Config;
        private readonly SlotSystem m_Slots;
        private readonly EntityRegistry m_Entities;
        private readonly LoadoutSystem m_Loadout;
        private readonly List<Entity> m_Created = new List<Entity>();

        public DebugExpeditionSetup(Session session, GameConfig config)
        {
            if (session == null)
                throw new ArgumentNullException(nameof(session));

            if (config == null)
                throw new ArgumentNullException(nameof(config));

            m_Config = config;
            m_Slots = session.Get<SlotSystem>();
            m_Entities = session.Get<EntityRegistry>();
            m_Loadout = session.Get<LoadoutSystem>();
        }

        /// <summary>
        /// Создать и выбрать отладочных героя и способности. false — экспедицию не начинать (предупреждение, созданные карты
        /// уничтожены): героя в конфиге нет, его нельзя создать или выбрать, экспедицию нельзя начать
        /// (<see cref="LoadoutSystem.CanStartExpedition"/>). Способность, которую нельзя создать или выбрать (не способность, не
        /// подходит герою, нет позиции), пропускается с предупреждением.
        /// </summary>
        public bool TryApply(LocationModel location)
        {
            if (m_Config.DebugHero == null)
            {
                Debug.LogWarning($"[Flow] {m_Config} has no debug hero: entering {location} without an expedition");
                return false;
            }

            if (!TryCreate(m_Config.DebugHero, out var hero, out var reason) || !m_Loadout.CanSetHero(hero, out reason))
                return Refuse(location, reason);

            m_Loadout.SetHero(hero);
            var index = 0;
            foreach (var model in m_Config.DebugAbilities)
            {
                if (model == null)
                    continue;

                if (TryCreate(model, out var ability, out reason) && m_Loadout.CanSetHand(index, ability, out reason))
                {
                    m_Loadout.SetHand(index++, ability);
                    continue;
                }

                Debug.LogWarning($"[Flow] Debug ability {model.Id} is skipped: {reason}");
                Destroy(ability);
            }

            return m_Loadout.CanStartExpedition(location, out reason) || Refuse(location, reason);
        }

        private bool TryCreate(EntityModel model, out Entity card, out string reason)
        {
            card = null;
            if (!m_Slots.CanCreate(model, m_Slots.Inventory, out reason))
                return false;

            card = m_Slots.Create(model, m_Slots.Inventory);
            m_Created.Add(card);
            return true;
        }

        private void Destroy(Entity card)
        {
            if (card == null)
                return;

            m_Created.Remove(card);
            m_Entities.Destroy(card);
        }

        private bool Refuse(LocationModel location, string reason)
        {
            Debug.LogWarning($"[Flow] Debug expedition: {reason}: entering {location} without an expedition");
            foreach (var card in m_Created)
                m_Entities.Destroy(card);

            m_Created.Clear();
            return false;
        }
    }
}
