using System;
using System.Collections.Generic;
using TheGrowth.Core.Variables;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Controls
{
    // Выбор объявленной переменной во всплывающем списке
    public static class VariablePicker
    {
        /// <param name="scope">Переменные только этой области; null - все, группами по областям.</param>
        /// <param name="current">Стоит сейчас - отмечена в списке; null - ничего.</param>
        /// <param name="present">Уже стоят в списке переменных - неактивны; null - нет.</param>
        /// <param name="canClear">Первым пунктом - <c>None</c> (значение null).</param>
        public static List<SearchPopupItem> CreateItems(
            VariableCatalog catalog,
            VariableScope? scope,
            string current = null,
            ICollection<string> present = null,
            bool canClear = false)
        {
            var items = new List<SearchPopupItem>();
            if (canClear)
                items.Add(new SearchPopupItem("None"));

            foreach (var declaration in catalog.Declarations)
            {
                if (scope != null && declaration.Scope != scope)
                    continue;

                var name = declaration.Name;
                items.Add(new SearchPopupItem(name, name)
                {
                    Group = declaration.Scope.ToText(),
                    Note = $"{declaration.Type.ToText()} · {VariableValueField.Format(declaration.DefaultValue)}",
                    Description = declaration.Description,
                    DisabledReason = present != null && present.Contains(name) ? "already added" : null,
                    IsCurrent = name == current,
                });
            }

            return items;
        }

        // Открыть список у anchor; picked - имя переменной, null - выбран None
        public static void Open(VisualElement anchor, List<SearchPopupItem> items, Action<string> picked)
        {
            SearchPopup.Open(
                anchor,
                items,
                item => picked((string)item.Value),
                "Search variable",
                "No variables: declare them in a Variables config ([Game]/Variables)");
        }
    }
}
