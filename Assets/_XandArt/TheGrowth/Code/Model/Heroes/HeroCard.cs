using System;
using TheGrowth.Core.Entities;
using UnityEngine;

namespace TheGrowth.Model.Heroes
{
    /// <summary>
    /// Настройки карты героя: компонент конфига карты со ссылкой на персонажа (обязательна). Тег <see cref="Tag"/> ставится
    /// вместе с компонентом: скрипты отличают героя по тегу, C#-код (подходит ли способность) - по компоненту. Несоответствие
    /// тега и компонента - предупреждение валидатора контента.
    /// </summary>
    [Serializable]
    [ComponentKey("hero_card")]
    public sealed class HeroCardSettings : ComponentSettings<HeroCard>
    {
        // Тег карт героев ([card] has tag Hero)
        public const string Tag = "Hero";

        [SerializeField]
        [Tooltip("Character of the hero card. Required.")]
        private CharacterModel m_Character;

        public HeroCardSettings()
        {
        }

        // Только тесты
        internal HeroCardSettings(CharacterModel character)
        {
            m_Character = character;
        }

        public CharacterModel Character
            => m_Character;
    }

    // Карта героя в игре: персонаж конфига. Состояния нет
    public sealed class HeroCard : ComponentBehaviour<HeroCardSettings>
    {
        public CharacterModel Character
            => Settings.Character;
    }
}
