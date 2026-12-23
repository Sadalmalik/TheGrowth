using TheGrowth.Core.Tags;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    // Один тег (string): чип или "+", если тег не задан; по клику - список реестра с пунктом None
    public sealed class TagNameField : VisualElement
    {
        private readonly SerializedProperty m_Tag;
        private readonly TagCatalog m_Catalog;
        private readonly VisualElement m_Content = new VisualElement();

        /// <param name="label">Подпись слева; null - без подписи.</param>
        public TagNameField(SerializedProperty tag, TagCatalog catalog, string label = null)
        {
            m_Tag = tag.Copy();
            m_Catalog = catalog;
            EditorControlTool.AddStyles(this);
            m_Content.AddToClassList("growth-chips");
            Add(label != null ? new FieldRow(label, m_Content) : m_Content);
            Refresh();
            this.TrackPropertyValue(m_Tag, _ => Refresh());
        }

        public void Refresh()
        {
            m_Content.Clear();
            if (m_Tag.hasMultipleDifferentValues)
            {
                m_Content.Add(new Chip(EditorControlTool.MixedText).OnClick(OpenPicker));
                return;
            }

            var tag = m_Tag.stringValue;
            m_Content.Add(string.IsNullOrEmpty(tag)
                ? EditorControlTool.CreateAddButton("Choose tag", _ => OpenPicker())
                : new TagChip(tag, m_Catalog).OnClick(OpenPicker));
        }

        // null - тега нет
        public void SetTag(string tag)
        {
            EditorControlTool.Edit(m_Tag, "Change Tag", property => property.stringValue = tag ?? string.Empty);
            Refresh();
        }

        private void OpenPicker()
        {
            bool isMixed = m_Tag.hasMultipleDifferentValues;
            var tag = isMixed ? null : m_Tag.stringValue;
            var items = TagPicker.CreateItems(m_Catalog, tag, canClear: isMixed || !string.IsNullOrEmpty(tag));
            TagPicker.Open(m_Content[0], items, SetTag);
        }
    }
}
