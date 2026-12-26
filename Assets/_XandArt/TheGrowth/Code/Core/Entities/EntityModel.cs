using System.Collections.Generic;
using TheGrowth.Core.Content;
using TheGrowth.Core.Tags;
using UnityEngine;

namespace TheGrowth.Core.Entities
{
    /// <summary>
    /// Конфиг сущности - единый для всех видов (<see cref="EntityKind"/>): вид, теги из реестра тегов (во время игры не
    /// меняются), переменные области "карта" со значениями по умолчанию, компоненты (<see cref="ComponentSettings"/>,
    /// <c>[SerializeReference]</c>). Одно пространство ID для всех видов. Создаётся пресетом вида (меню
    /// <c>[Game]/Entity/...</c>): пресет добавляет обязательные компоненты вида, инспектор не даёт их удалить, сборка реестра
    /// контента дописывает недостающие. Ссылка на конфиг определённого вида - поле с <see cref="ModelKindAttribute"/>.
    /// Логика - файл скрипта <c>&lt;имя ассета&gt;.script</c> в папке конфига: привязку (<see cref="ScriptId"/>) записывает
    /// сборка реестра контента. Экземпляр в игре - <see cref="Entity"/>.
    /// </summary>
    public sealed class EntityModel : ContentAsset
    {
        [SerializeField]
        private EntityKind m_Kind;

        // Не m_Script: это имя Unity занимает ссылкой на класс в YAML ассета
        [SerializeField]
        [Tooltip("Id of the script file '<asset name>.script' next to the asset. Written by the content registry build.")]
        private string m_ScriptId;

        [SerializeField]
        [TagName]
        [Tooltip("Tags from the tag registry. They don't change in the game.")]
        private List<string> m_Tags = new List<string>();

        [SerializeField]
        [Tooltip("Card variables of the entity and their defaults. Other card variables are read as their declared defaults and can't be written.")]
        private List<EntityVariable> m_Variables = new List<EntityVariable>();

        [SerializeReference]
        private List<ComponentSettings> m_Components = new List<ComponentSettings>();

        public EntityKind Kind => m_Kind;

        // ID файла скрипта сущности (хуки, свойства); файла нет - пусто
        public string ScriptId => m_ScriptId;

        public IReadOnlyList<string> Tags => TagList;

        public IReadOnlyList<EntityVariable> Variables => VariableList;

        // Настройки компонентов в порядке конфига; пустой элемент или пропавший тип - null
        public IReadOnlyList<ComponentSettings> Components => ComponentList;

        // Только редактор и тесты
        internal List<string> TagList => m_Tags ??= new List<string>();

        // Только редактор и тесты
        internal List<EntityVariable> VariableList => m_Variables ??= new List<EntityVariable>();

        // Только редактор и тесты
        internal List<ComponentSettings> ComponentList => m_Components ??= new List<ComponentSettings>();

        public bool HasTag(string tag)
        {
            return tag != null && m_Tags != null && m_Tags.Contains(tag);
        }

        // Настройки с ключом key; нет - null
        public ComponentSettings FindSettings(string key)
        {
            foreach (var settings in ComponentList)
            {
                if (settings != null && settings.Key == key)
                    return settings;
            }

            return null;
        }

        // Настройки компонента типа T; нет - null
        public T FindSettings<T>() where T : ComponentSettings
        {
            foreach (var settings in ComponentList)
            {
                if (settings is T typed)
                    return typed;
            }

            return null;
        }

        // Только редактор (пресеты, смена вида) и тесты
        internal void SetKind(EntityKind kind)
        {
            m_Kind = kind;
        }

        // Только редактор (сборка реестра контента) и тесты
        internal void SetScript(string scriptId)
        {
            m_ScriptId = string.IsNullOrEmpty(scriptId) ? null : scriptId;
        }
    }
}
