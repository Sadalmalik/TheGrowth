using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Controls;

namespace TheGrowth.EditorTools.Scripting
{
    // Шаблоны узлов в списке выбора: группами по категориям
    internal static class ScriptTemplateItems
    {
        /// <param name="categories">Порядок групп (<see cref="ScriptCategory"/>).</param>
        public static IEnumerable<ScriptTemplate> Sort(
            IEnumerable<ScriptTemplate> templates,
            IReadOnlyList<string> categories)
        {
            return templates
                .OrderBy(template => GetCategoryIndex(template, categories))
                .ThenBy(ScriptTemplateLabel.GetText, StringComparer.Ordinal);
        }

        // Категории нет только у тестовых узлов: они в конце
        private static int GetCategoryIndex(ScriptTemplate template, IReadOnlyList<string> categories)
        {
            for (var i = 0; i < categories.Count; i++)
            {
                if (categories[i] == template.Category)
                    return i;
            }

            return categories.Count;
        }

        public static SearchPopupItem Create(ScriptTemplate template, object value)
        {
            return new SearchPopupItem(ScriptTemplateLabel.GetText(template), value)
            {
                Group = template.Category ?? "Other",
                Description = template.Description,
                CreateContent = () => new ScriptTemplateLabel(template),
            };
        }

        // Каталог "+ command": команды, разрешенные в файлах этого типа; данные пункта - шаблон
        public static List<SearchPopupItem> CreateCommands(ScriptRegistry registry, ScriptFileKind kind)
        {
            var templates = registry.Commands.Where(template => ScriptSyntax.IsAllowed(template.Context, kind));
            return Sort(templates, ScriptCategory.Commands).Select(template => Create(template, template)).ToList();
        }
    }
}
