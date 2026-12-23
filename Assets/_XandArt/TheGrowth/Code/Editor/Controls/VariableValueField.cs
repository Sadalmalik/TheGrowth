using System.Globalization;
using TheGrowth.Core.Variables;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Значение переменной (текст в <see cref="SerializedProperty"/>) полем по типу: <c>int</c> - целое число, <c>bool</c> -
    /// галочка, <c>string</c> - текст. Пустой текст - значение по умолчанию, серым; вернуть его - очистить поле или пункт
    /// <c>Use Default</c> контекстного меню. Записанный текст не подходит к типу - красная обводка. Число - текстовое поле:
    /// у числового поля Unity нет пустого значения, и оно не показало бы неподходящий текст.
    /// </summary>
    public sealed class VariableValueField : VisualElement
    {
        private readonly SerializedProperty m_Text;
        private readonly TextField m_Field = new TextField { isDelayed = true };
        private readonly Toggle m_Toggle = new Toggle();
        private VariableType? m_Type;
        private object m_Default;
        private string m_DefaultNote;

        public VariableValueField(SerializedProperty text)
        {
            m_Text = text.Copy();
            EditorControlTool.AddStyles(this);
            AddToClassList("growth-value");
            m_Field.RegisterValueChangedCallback(HandleText);
            m_Toggle.RegisterValueChangedCallback(evt => SetText(Format(evt.newValue)));
            Add(m_Field);
            Add(m_Toggle);
            this.AddManipulator(new ContextualMenuManipulator(evt => evt.menu.AppendAction(
                "Use Default",
                _ => SetText(string.Empty),
                IsSet ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled)));
            Refresh();
            this.TrackPropertyValue(m_Text, _ => Refresh());
        }

        // Значение задано (хотя бы у одного из объектов); нет - действует значение по умолчанию
        public bool IsSet => m_Text.hasMultipleDifferentValues || !string.IsNullOrEmpty(m_Text.stringValue);

        // Записанный текст не подходит к типу; null - подходит
        public string Error { get; private set; }

        // Значение для показа: строка - в кавычках, int и bool - как в конфиге
        public static string Format(object value)
        {
            return value switch
            {
                bool flag => flag ? "true" : "false",
                int number => number.ToString(CultureInfo.InvariantCulture),
                _ => $"\"{value}\"",
            };
        }

        /// <summary>Тип и значение по умолчанию: при создании и при их смене.</summary>
        /// <param name="type">null - тип неизвестен: текст как есть.</param>
        /// <param name="defaultNote">Пометка после значения по умолчанию (<c>default</c>); null - только значение.</param>
        public void SetType(VariableType? type, object defaultValue, string defaultNote = null)
        {
            m_Type = type;
            m_Default = defaultValue;
            m_DefaultNote = defaultNote;
            Refresh();
        }

        // Записать текст; не подходит к типу - значение остается прежним. Пусто - значение по умолчанию
        public void SetText(string text)
        {
            if (TryNormalize(text, out string normalized))
                EditorControlTool.Edit(m_Text, "Change Variable Value", property => property.stringValue = normalized);

            Refresh();
        }

        public void Refresh()
        {
            bool isMixed = m_Text.hasMultipleDifferentValues;
            var text = isMixed ? string.Empty : m_Text.stringValue;
            object value = null;
            string error = null;
            if (m_Type is { } type)
                VariableDeclaration.TryParse(type, text, out value, out error);

            Error = error;
            EditorControlTool.SetError(this, error);

            bool isBool = m_Type == VariableType.Bool;
            m_Field.EnableInClassList("growth-hidden", isBool);
            m_Toggle.EnableInClassList("growth-hidden", !isBool);
            m_Toggle.SetValueWithoutNotify((IsSet ? value : m_Default) is true);
            m_Toggle.EnableInClassList("growth-value--default", !IsSet);

            m_Field.SetValueWithoutNotify(text);
            m_Field.showMixedValue = isMixed;
            m_Toggle.showMixedValue = isMixed;
            m_Field.textEdition.placeholder = GetPlaceholder();
            if (error == null && !IsSet && m_Type != null)
                tooltip = $"Not set: the default value {Format(m_Default)} is used";
        }

        private void HandleText(ChangeEvent<string> evt)
        {
            evt.StopPropagation();
            SetText(evt.newValue);
        }

        private string GetPlaceholder()
        {
            if (m_Type == null)
                return string.Empty;

            return m_DefaultNote != null ? $"{Format(m_Default)} — {m_DefaultNote}" : Format(m_Default);
        }

        private bool TryNormalize(string text, out string normalized)
        {
            normalized = text;
            if (m_Type == null || m_Type == VariableType.String || string.IsNullOrEmpty(text))
                return true;

            if (string.IsNullOrWhiteSpace(text))
            {
                normalized = string.Empty;
                return true;
            }

            if (!VariableDeclaration.TryParse(m_Type.Value, text, out object value, out _))
                return false;

            normalized = Format(value);
            return true;
        }
    }
}
