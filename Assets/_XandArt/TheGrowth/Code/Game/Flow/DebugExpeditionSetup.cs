using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.Model;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using UnityEngine;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Отладочная экспедиция (Play из сцены экспедиции, <see cref="NewGameRequest"/>): герой и карты руки пресета
    /// (<see cref="ExpeditionPreset"/>) создаются в инвентаре новой сессии и выбираются для экспедиции. Пресет шага сюжета
    /// (<c>StoryStep</c>, E09) займёт то же место - между созданием сессии и входом в локацию.
    /// </summary>
    public sealed class DebugExpeditionSetup
    {
        private readonly SlotSystem m_Slots;
        private readonly EntityRegistry m_Entities;
        private readonly LoadoutSystem m_Loadout;
        private readonly List<Entity> m_Created = new List<Entity>();

        public DebugExpeditionSetup(Session session)
        {
            if (session == null)
                throw new ArgumentNullException(nameof(session));

            m_Slots = session.Get<SlotSystem>();
            m_Entities = session.Get<EntityRegistry>();
            m_Loadout = session.Get<LoadoutSystem>();
        }

        /// <summary>
        /// Создать и выбрать героя и карты руки пресета. false - экспедицию не начинать (предупреждение, созданные карты
        /// уничтожены): пресета нет (null), героя нельзя создать или выбрать, экспедицию нельзя начать
        /// (<see cref="LoadoutSystem.CanStartExpedition"/>). Карта, которая не попадает в руку
        /// (<see cref="ExpeditionPreset.CheckHand"/>), пропускается с предупреждением.
        /// </summary>
        public bool TryApply(LocationModel location, ExpeditionPreset preset)
        {
            if (preset == null)
            {
                Debug.LogWarning($"[Flow] {location} has no expedition presets: entering it without an expedition");
                return false;
            }

            if (!HeroRules.CanBeHero(preset.Hero, out string reason) || !TryCreate(preset.Hero, out Entity hero, out reason))
                return Refuse(location, preset, reason);

            m_Loadout.SetHero(hero);
            var reasons = preset.CheckHand(m_Loadout.HandCapacity);
            var index = 0;
            for (var i = 0; i < reasons.Length; i++)
            {
                reason = reasons[i];
                if (reason == null && TryCreate(preset.Hand[i], out Entity card, out reason))
                    m_Loadout.SetHand(index++, card);
                else
                    Debug.LogWarning($"[Flow] {preset}: hand[{i}] is skipped: {reason}");
            }

            return m_Loadout.CanStartExpedition(location, out reason) || Refuse(location, preset, reason);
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

        private bool Refuse(LocationModel location, ExpeditionPreset preset, string reason)
        {
            Debug.LogWarning($"[Flow] {preset}: {reason}: entering {location} without an expedition");
            foreach (var card in m_Created)
                m_Entities.Destroy(card);

            m_Created.Clear();
            return false;
        }
    }
}
