using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Tags;
using TheGrowth.EditorTools.Content;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    // Выбор тега из реестра во всплывающем списке; проверка имени тега
    public static class TagPicker
    {
        // Ошибка имени тега; null - тег объявлен. Без catalog реестр не сверяется
        public static string GetError(string tag, TagCatalog catalog)
        {
            if (string.IsNullOrEmpty(tag))
                return "tag is empty";

            return catalog == null || catalog.Contains(tag) ? null : $"tag '{tag}' is not declared";
        }

        // То же для строки списка index: еще и повтор тега, который стоит раньше
        public static string GetError(IReadOnlyList<string> tags, int index, TagCatalog catalog)
        {
            var tag = tags[index];
            bool isRepeated = !string.IsNullOrEmpty(tag) && tags.Take(index).Contains(tag);
            return isRepeated ? $"tag '{tag}' is set twice" : GetError(tag, catalog);
        }

        /// <param name="current">Стоит сейчас - отмечен в списке; null - ничего.</param>
        /// <param name="present">Уже стоят в списке тегов - неактивны; null - нет.</param>
        /// <param name="canClear">Первым пунктом - <c>None</c> (значение null).</param>
        public static List<SearchPopupItem> CreateItems(
            TagCatalog catalog,
            string current = null,
            ICollection<string> present = null,
            bool canClear = false)
        {
            var items = new List<SearchPopupItem>();
            if (canClear)
                items.Add(new SearchPopupItem("None"));

            foreach (var tag in catalog.Tags)
            {
                var name = tag.Name;
                items.Add(new SearchPopupItem(name, name)
                {
                    Description = tag.Description,
                    DisabledReason = present != null && present.Contains(name) ? "already added" : null,
                    IsCurrent = name == current,
                    CreateContent = () => new TagChip(name, catalog),
                });
            }

            return items;
        }

        // Открыть список у anchor; picked - имя тега, null - выбран None
        public static void Open(VisualElement anchor, List<SearchPopupItem> items, Action<string> picked)
        {
            SearchPopup.Open(
                anchor,
                items,
                item => picked((string)item.Value),
                "Search tag",
                $"No tags: declare them in a Tags config ([Game]/Tags) under {ContentRegistryBuilder.ContentRoot}");
        }
    }
}
