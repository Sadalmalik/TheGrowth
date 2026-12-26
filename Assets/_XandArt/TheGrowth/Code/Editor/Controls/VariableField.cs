using TheGrowth.Core.Variables;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Одна переменная (имя в <c>string</c>): поле с именем, типом и областью или <c>+</c>, если переменная не задана; по
    /// клику - список объявленных переменных с пунктом <c>None</c>. Необъявленная или другой области - красная.
    /// </summary>
    public sealed class VariableField : VisualElement
    {
        private readonly SerializedProperty m_Name;
        private readonly VariableCatalog m_Catalog;
        private readonly VariableScope? m_Scope;
        private readonly VisualElement m_Content = new VisualElement();

        /// <param name="scope">Нужная область; null - любая.</param>
        /// <param name="label">Подпись слева; null - без подписи.</param>
        public VariableField(
            SerializedProperty name,
            VariableCatalog catalog,
            VariableScope? scope = null,
            string label = null)
        {
            m_Name = name.Copy();
            m_Catalog = catalog;
            m_Scope = scope;
            EditorControlTool.AddStyles(this);
            Add(label != null ? new FieldRow(label, m_Content) : m_Content);
            Refresh();
            this.TrackPropertyValue(m_Name, _ => Refresh());
        }

        public void Refresh()
        {
            m_Content.Clear();
            if (m_Name.hasMultipleDifferentValues)
            {
                m_Content.Add(CreateSelector(EditorControlTool.MixedText, null));
                return;
            }

            m_Content.Add(string.IsNullOrEmpty(m_Name.stringValue)
                ? EditorControlTool.CreateAddButton("Choose variable", _ => OpenPicker())
                : CreateVariable(m_Name.stringValue));
        }

        // null - переменной нет
        public void SetVariable(string name)
        {
            EditorControlTool.Edit(m_Name, "Change Variable", property => property.stringValue = name ?? string.Empty);
            Refresh();
        }

        private VisualElement CreateVariable(string name)
        {
            var error = m_Catalog.CheckName(name, m_Scope, out VariableDeclaration declaration);
            var note = declaration != null ? $"{declaration.Type.ToText()} · {declaration.Scope.ToText()}" : "?";
            var selector = CreateSelector(name, note);
            EditorControlTool.SetError(selector, error);
            if (error == null)
                selector.tooltip = declaration.Description;

            return selector;
        }

        private VisualElement CreateSelector(string name, string note)
        {
            var selector = new VisualElement();
            selector.AddToClassList("growth-variable");
            selector.AddManipulator(new Clickable(OpenPicker));

            var nameLabel = new Label(name);
            nameLabel.AddToClassList("growth-variable__reference");
            selector.Add(nameLabel);

            var noteLabel = new Label(note);
            noteLabel.AddToClassList("growth-variable__note");
            selector.Add(noteLabel);

            var arrow = new Label("▾");
            arrow.AddToClassList("growth-variable__arrow");
            selector.Add(arrow);
            return selector;
        }

        private void OpenPicker()
        {
            bool isMixed = m_Name.hasMultipleDifferentValues;
            var name = isMixed ? null : m_Name.stringValue;
            var items = VariablePicker.CreateItems(m_Catalog, m_Scope, name, canClear: isMixed || !string.IsNullOrEmpty(name));
            VariablePicker.Open(m_Content[0], items, SetVariable);
        }
    }
}
