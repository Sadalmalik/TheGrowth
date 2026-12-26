using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    // Выбор конфига сущности во всплывающем списке: только конфиги нужных видов
    public static class ModelPicker
    {
        // Конфиги сущностей проекта нужных видов, по имени
        public static List<EntityModel> FindModels(ModelKindAttribute kinds)
        {
            return AssetDatabase.FindAssets($"t:{nameof(EntityModel)}")
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Select(path => AssetDatabase.LoadAssetAtPath<EntityModel>(path))
                .Where(model => model != null && kinds.Accepts(model.Kind))
                .OrderBy(ContentCatalogTool.GetName, StringComparer.Ordinal)
                .ToList();
        }

        /// <param name="current">Стоит сейчас - отмечен в списке; null - ничего.</param>
        /// <param name="getNote">Подпись справа; null - без подписей.</param>
        /// <param name="canClear">Первым пунктом - <c>None</c> (значение null).</param>
        public static List<SearchPopupItem> CreateItems(
            ModelKindAttribute kinds,
            EntityModel current = null,
            Func<EntityModel, string> getNote = null,
            bool canClear = false)
        {
            var items = new List<SearchPopupItem>();
            if (canClear)
                items.Add(new SearchPopupItem("None"));

            foreach (var model in FindModels(kinds))
            {
                items.Add(new SearchPopupItem(ContentCatalogTool.GetName(model), model)
                {
                    Note = getNote?.Invoke(model),
                    IsCurrent = model == current,
                });
            }

            return items;
        }

        // Открыть список у anchor; picked - конфиг, null - выбран None
        public static SearchPopup Open(
            VisualElement anchor,
            ModelKindAttribute kinds,
            List<SearchPopupItem> items,
            Action<EntityModel> picked)
        {
            var kind = kinds.Describe();
            return SearchPopup.Open(
                anchor,
                items,
                item => picked((EntityModel)item.Value),
                $"Search {kind}",
                $"No configs of kind {kind} in the project");
        }
    }
}
