using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Controls;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    // Выбор типа нового компонента конфига во всплывающем списке: имя, ключ; уже добавленные - неактивны
    public static class ComponentPicker
    {
        public static List<SearchPopupItem> CreateItems(EntityModel model, IEnumerable<Type> types)
        {
            return types.Select(type => CreateItem(model, type)).ToList();
        }

        private static SearchPopupItem CreateItem(EntityModel model, Type type)
        {
            string disabledReason = null;
            if (!EntityModelEditing.CanAdd(model, type, out _))
                disabledReason = EntityModelEditing.IsUsableType(type, out string typeError) ? "already added" : typeError;

            return new SearchPopupItem(EntityModelEditing.GetDisplayName(type), type)
            {
                Note = ComponentKeyAttribute.GetKey(type),
                DisabledReason = disabledReason,
            };
        }

        public static void Open(VisualElement anchor, EntityModel model, Action<Type> picked)
        {
            SearchPopup.Open(
                anchor,
                CreateItems(model, EntityModelEditing.FindComponentTypes()),
                item => picked((Type)item.Value),
                "Search component",
                "No component types");
        }
    }
}
