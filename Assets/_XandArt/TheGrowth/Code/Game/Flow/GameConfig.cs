using TheGrowth.Core.Content;
using TheGrowth.Model.Locations;
using UnityEngine;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Настройки игры: стартовая локация новой игры (позже - стартовый шаг сюжета), интервал таймера автосейва. Конфиг контента,
    /// а не поле <c>GameStarter</c>: это данные игры, их проверяет валидатор контента и читают тесты без сцены. Читает только
    /// <see cref="GameFlow"/> (и таймер автосейва), поэтому тип - в слое Game. В проекте один, на него ссылается
    /// <c>GameStarter</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ContentAsset
    {
        // Интервал таймера автосейва по умолчанию, секунды (как в прототипе - 5 минут)
        public const float DefaultAutosaveInterval = 300f;

        [SerializeField]
        private LocationModel m_StartLocation;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Autosave timer interval, seconds. Counted in the hub and the expedition, not while paused; any save restarts it. 0 - no timer.")]
        private float m_AutosaveInterval = DefaultAutosaveInterval;

        public LocationModel StartLocation => m_StartLocation;

        // Интервал таймера автосейва, секунды; 0 - таймер выключен
        public float AutosaveInterval => m_AutosaveInterval;
    }
}
