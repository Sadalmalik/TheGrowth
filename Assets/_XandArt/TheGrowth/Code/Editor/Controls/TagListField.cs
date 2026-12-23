using System.Collections.Generic;
using TheGrowth.Core.Tags;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Список тегов (<c>List&lt;string&gt;</c>): чипы в строку, <c>✕</c> на чипе под курсором, в конце <c>+</c> со списком
    /// реестра. Тег не из реестра, пустой или повторный - красный с причиной в подсказке.
    /// </summary>
    public sealed class TagListField : VisualElement
    {
        private readonly SerializedProperty m_Tags;
        private readonly TagCatalog m_Catalog;
        private readonly VisualElement m_Chips = new VisualElement();

        /// <param name="label">Подпись слева; null - без подписи.</param>
        public TagListField(SerializedProperty tags, TagCatalog catalog, string label = null)
        {
            m_Tags = tags.Copy();
            m_Catalog = catalog;
            EditorControlTool.AddStyles(this);
            m_Chips.AddToClassList("growth-chips");
            Add(label != null ? new FieldRow(label, m_Chips) : m_Chips);
            Refresh();
            this.TrackPropertyValue(m_Tags, _ => Refresh());
        }

        public void Refresh()
        {
            m_Chips.Clear();
            if (m_Tags.serializedObject.isEditingMultipleObjects)
            {
                m_Chips.Add(EditorControlTool.CreateMultiEditNote());
                return;
            }

            var tags = GetTags();
            for (var i = 0; i < tags.Count; i++)
            {
                var index = i;
                var chip = new TagChip(tags[i], m_Catalog, TagPicker.GetError(tags, i, m_Catalog));
                m_Chips.Add(chip.OnRemove("Remove tag", () => RemoveTag(index)));
            }

            m_Chips.Add(EditorControlTool.CreateAddButton("Add tag", OpenPicker));
        }

        public void AddTag(string tag)
        {
            EditorControlTool.Edit(m_Tags, "Add Tag", tags =>
            {
                tags.arraySize++;
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            });
            Refresh();
        }

        public void RemoveTag(int index)
        {
            EditorControlTool.Edit(m_Tags, "Remove Tag", tags => tags.DeleteArrayElementAtIndex(index));
            Refresh();
        }

        private void OpenPicker(VisualElement anchor)
        {
            TagPicker.Open(anchor, TagPicker.CreateItems(m_Catalog, present: GetTags()), AddTag);
        }

        private List<string> GetTags()
        {
            var tags = new List<string>(m_Tags.arraySize);
            for (var i = 0; i < m_Tags.arraySize; i++)
                tags.Add(m_Tags.GetArrayElementAtIndex(i).stringValue);

            return tags;
        }
    }
}
