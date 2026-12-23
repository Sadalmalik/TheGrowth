using System;
using UnityEngine;

namespace TheGrowth.Core.Tags
{
    /// <summary>
    /// Объявление тега в конфиге (<see cref="TagDeclarations"/>): имя, описание, цвет чипа в редакторе. Имя -
    /// стабильный ID: на него ссылаются конфиги (карты, слоты поля) и скрипты; формат - <see cref="TagCatalog.IsValidName"/>.
    /// </summary>
    [Serializable]
    public sealed class TagDeclaration
    {
        [SerializeField]
        [Tooltip("Stable id for configs and scripts: letters, digits, '_', not starting with a digit.")]
        private string m_Name;

        [SerializeField]
        [TextArea]
        private string m_Description;

        [SerializeField]
        [Tooltip("Own chip color in the editor; off - the default color")]
        private bool m_OverrideColor;

        [SerializeField]
        [ColorUsage(false)]
        [Tooltip("Chip background in the editor; the text color is chosen to be readable on it")]
        private Color m_Color = new Color32(0x46, 0x60, 0x7A, 0xFF);

        // Для сериализации Unity
        public TagDeclaration()
        {
        }

        public TagDeclaration(string name, string description = null, Color? color = null)
        {
            m_Name = name;
            m_Description = description;
            m_OverrideColor = color.HasValue;
            m_Color = color ?? m_Color;
        }

        public string Name => m_Name;

        public string Description => m_Description;

        // null - цвет по умолчанию. Всегда непрозрачный: альфа в поле скрыта, а у нового элемента списка может быть нулевой
        public Color? Color => m_OverrideColor ? new Color(m_Color.r, m_Color.g, m_Color.b) : (Color?)null;

        public override string ToString()
        {
            return m_Name;
        }
    }
}
