using System.Collections.Generic;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Model.Locations;
using UnityEngine;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Настройки игры: стартовая локация новой игры (позже — стартовый шаг сюжета), интервал таймера автосейва, отладочный
    /// герой и способности для Play из сцены экспедиции («Run as game»: новая игра в локации экспедиции). Конфиг контента, а не
    /// поле <c>GameStarter</c>: это данные игры, их проверяет валидатор контента и читают тесты без сцены. Читает только
    /// <see cref="GameFlow"/> (и таймер автосейва), поэтому тип — в слое Game. В проекте один, на него ссылается
    /// <c>GameStarter</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ContentAsset
    {
        /// <summary>Интервал таймера автосейва по умолчанию, секунды (как в прототипе — 5 минут).</summary>
        public const float DefaultAutosaveInterval = 300f;

        [SerializeField]
        private LocationModel m_StartLocation;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Autosave timer interval, seconds. Counted in the hub and the expedition, not while paused; any save restarts it. 0 — no timer.")]
        private float m_AutosaveInterval = DefaultAutosaveInterval;

        [Header("Debug")]
        [SerializeField]
        [ModelKind(EntityKind.Card)]
        [Tooltip("Play from an expedition scene (Run as game): the hero card is created in the inventory and selected for the expedition.")]
        private EntityModel m_DebugHero;

        [SerializeField]
        [ModelKind(EntityKind.Card)]
        [Tooltip("Play from an expedition scene: ability cards created in the inventory and selected into the hand, in this order.")]
        private List<EntityModel> m_DebugAbilities = new List<EntityModel>();

        public LocationModel StartLocation => m_StartLocation;

        /// <summary>Интервал таймера автосейва, секунды; 0 — таймер выключен.</summary>
        public float AutosaveInterval => m_AutosaveInterval;

        /// <summary>Карта отладочного героя (Play из сцены экспедиции); null — экспедиция при таком старте не начинается.</summary>
        public EntityModel DebugHero => m_DebugHero;

        /// <summary>Карты отладочных способностей по позициям руки.</summary>
        public IReadOnlyList<EntityModel> DebugAbilities => m_DebugAbilities;
    }
}
