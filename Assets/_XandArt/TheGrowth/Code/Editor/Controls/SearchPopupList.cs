using System;
using System.Collections.Generic;
using System.Linq;

namespace TheGrowth.EditorTools.Controls
{
    /// <summary>
    /// Состояние всплывающего списка без отрисовки: поиск, порядок по группам, выделенный пункт. Пункт подходит, если его имя
    /// или описание содержат все слова запроса без учета регистра; сначала - те, у кого все слова в имени. Стрелки пропускают
    /// неактивные пункты и с края переходят на другой край.
    /// </summary>
    public sealed class SearchPopupList
    {
        private readonly List<SearchPopupItem> m_Items;
        private readonly List<SearchPopupItem> m_Visible = new List<SearchPopupItem>();

        public SearchPopupList(IEnumerable<SearchPopupItem> items)
        {
            // GroupBy сохраняет порядок групп и порядок внутри группы
            m_Items = items.GroupBy(item => item.Group ?? string.Empty).SelectMany(group => group).ToList();
            SetQuery(string.Empty);
        }

        // Все пункты в порядке показа
        public IReadOnlyList<SearchPopupItem> Items => m_Items;

        // Пункты, подходящие под запрос
        public IReadOnlyList<SearchPopupItem> Visible => m_Visible;

        // Индекс в Visible; -1 - выделять нечего
        public int HighlightedIndex { get; private set; }

        public SearchPopupItem Highlighted => HighlightedIndex >= 0 ? m_Visible[HighlightedIndex] : null;

        public void SetQuery(string query)
        {
            var words = (query ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            m_Visible.Clear();
            m_Visible.AddRange(m_Items.Where(item => IsNameMatch(item, words)));
            m_Visible.AddRange(m_Items.Where(item => !IsNameMatch(item, words) && IsMatch(item, words)));
            HighlightedIndex = FindInitial(words);
        }

        private static bool IsNameMatch(SearchPopupItem item, string[] words)
        {
            return words.All(word => Contains(item.Name, word));
        }

        private static bool IsMatch(SearchPopupItem item, string[] words)
        {
            return words.All(word => Contains(item.Name, word) || Contains(item.Description, word));
        }

        private static bool Contains(string text, string word)
        {
            return text != null && text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Без запроса - текущий пункт, с запросом - имя, начинающееся с него; иначе первый активный
        private int FindInitial(string[] words)
        {
            var index = words.Length == 0
                ? m_Visible.FindIndex(item => item.IsCurrent)
                : m_Visible.FindIndex(
                    item => item.IsEnabled && item.Name.StartsWith(words[0], StringComparison.OrdinalIgnoreCase));

            return index >= 0 ? index : m_Visible.FindIndex(item => item.IsEnabled);
        }

        public void Highlight(int index)
        {
            if (index >= 0 && index < m_Visible.Count)
                HighlightedIndex = index;
        }

        // Сдвинуть выделение: direction 1 - вниз, -1 - вверх
        public void Move(int direction)
        {
            var count = m_Visible.Count;
            var index = HighlightedIndex >= 0
                ? HighlightedIndex
                : direction > 0
                    ? -1
                    : count;
            for (var i = 0; i < count; i++)
            {
                index = (index + direction + count) % count;
                if (!m_Visible[index].IsEnabled)
                    continue;

                HighlightedIndex = index;
                return;
            }
        }
    }
}
