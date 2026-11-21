using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TheGrowth.Core.Variables
{
    /// <summary>
    /// Объявление переменной в конфиге (<see cref="VariableDeclarations"/>): имя, область, тип, значение по умолчанию,
    /// описание, прежние имена. Имя - стабильный ID: на него ссылаются скрипты и сохранения. Переименование - новое имя,
    /// старое - в <see cref="PreviousNames"/>: сейв читается по прежнему имени, скрипт с прежним именем - ошибка разбора
    /// с подсказкой. Значение по умолчанию - текстом: <c>true</c> / <c>false</c>, целое число, строка как есть; пусто -
    /// <c>false</c>, <c>0</c>, <c>""</c>.
    /// </summary>
    [Serializable]
    public sealed class VariableDeclaration
    {
        [SerializeField]
        [Tooltip("Stable id for scripts and saves: letters, digits, '_', not starting with a digit. Renaming - keep the old name in Previous Names.")]
        private string m_Name;

        [SerializeField]
        [Tooltip("Game - saved in the slot ($name). Card - stored by the card ([card].name). Profile - outside save slots ($name). " +
            "Expedition - while an expedition is active, reset at its start ($name).")]
        private VariableScope m_Scope;

        [SerializeField]
        private VariableType m_Type;

        [SerializeField]
        [Tooltip("Bool: true / false. Int: integer. String: text as is. Empty - false, 0, empty string.")]
        private string m_Default;

        [SerializeField]
        [TextArea]
        private string m_Description;

        [SerializeField]
        [Tooltip("Former names: saves with these names are read into this variable; scripts with them are errors.")]
        private List<string> m_PreviousNames = new List<string>();

        [NonSerialized]
        private string m_ParsedDefault;

        [NonSerialized]
        private VariableType m_ParsedType;

        [NonSerialized]
        private object m_DefaultValue;

        // Для сериализации Unity
        public VariableDeclaration()
        {
        }

        public VariableDeclaration(
            string name,
            VariableScope scope,
            VariableType type,
            string defaultValue = null,
            string description = null,
            params string[] previousNames)
        {
            m_Name = name;
            m_Scope = scope;
            m_Type = type;
            m_Default = defaultValue;
            m_Description = description;
            m_PreviousNames = new List<string>(previousNames ?? Array.Empty<string>());
        }

        public string Name
            => m_Name;

        public VariableScope Scope
            => m_Scope;

        public VariableType Type
            => m_Type;

        // Тип значения в коде: bool, int, string
        public Type ValueType
            => m_Type.ToClrType();

        // Значение по умолчанию текстом, как в конфиге
        public string DefaultText
            => m_Default;

        public string Description
            => m_Description;

        public IReadOnlyList<string> PreviousNames
            => m_PreviousNames ?? (IReadOnlyList<string>)Array.Empty<string>();

        // Значение по умолчанию; текст не разбирается (ошибка конфига, ее показывает валидатор) - нулевое значение типа
        public object DefaultValue
        {
            get
            {
                if (m_DefaultValue != null
                    && m_ParsedType == m_Type
                    && string.Equals(m_ParsedDefault, m_Default, StringComparison.Ordinal))
                    return m_DefaultValue;

                m_DefaultValue = TryParseDefault(out var value, out _) ? value : m_Type.GetZeroValue();
                m_ParsedDefault = m_Default;
                m_ParsedType = m_Type;
                return m_DefaultValue;
            }
        }

        // Значение по умолчанию из текста. false - текст не подходит к типу (error)
        public bool TryParseDefault(out object value, out string error)
        {
            if (TryParse(m_Type, m_Default, out value, out error))
                return true;

            error = "default value " + error;
            return false;
        }

        /// <summary>
        /// Значение типа <paramref name="type"/> из текста конфига: <c>true</c> / <c>false</c>, целое, строка как есть; пусто -
        /// <c>false</c>, <c>0</c>, <c>""</c>. false - текст не подходит к типу (<paramref name="error"/>).
        /// </summary>
        public static bool TryParse(VariableType type, string text, out object value, out string error)
        {
            error = null;
            if (type == VariableType.String)
            {
                value = text ?? string.Empty;
                return true;
            }

            var trimmed = text?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                value = type.GetZeroValue();
                return true;
            }

            value = null;
            switch (type)
            {
                case VariableType.Bool:
                    if (trimmed is "true" or "false")
                        value = trimmed == "true";

                    break;
                case VariableType.Int:
                    if (int.TryParse(trimmed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
                        value = number;

                    break;
            }

            if (value != null)
                return true;

            error = $"'{text}' is not a valid {type.ToText()} ({(type == VariableType.Bool ? "true or false" : "integer")})";
            return false;
        }

        public override string ToString()
        {
            return $"{m_Scope.ToText()} {m_Type.ToText()} {m_Name}";
        }
    }
}
