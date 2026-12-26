using System.Collections.Generic;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using TheGrowth.Model.Cards;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.SceneObjects;

namespace TheGrowth.EditorTools.Scripting
{
    // Что добавить: ровно одно из трех
    public sealed class ScriptSectionChoice
    {
        public string Property { get; internal set; }

        public string Section { get; internal set; }

        // Секция, имя которой вводят
        public bool IsCustom { get; internal set; }
    }

    // Пункты "+ Hook or property"; данные пункта - ScriptSectionChoice
    public static class ScriptSectionItems
    {
        private const string AddedReason = "already added";

        public static List<SearchPopupItem> Create(ScriptRegistry registry, ScriptFile file, ScriptFileRole role)
        {
            var items = new List<SearchPopupItem>();
            if (role == ScriptFileRole.Entity)
            {
                foreach (var property in registry.Properties)
                {
                    items.Add(new SearchPopupItem(property.Name, new ScriptSectionChoice { Property = property.Name })
                    {
                        Group = "Properties",
                        Description = property.Description,
                        DisabledReason = file.TryGetProperty(property.Name, out _) ? AddedReason : null,
                    });
                }

                AddSections(items, file, CardHooks.All, "Hooks");
            }

            if (role == ScriptFileRole.SceneObject)
                AddSections(items, file, SceneObjectHooks.All, "Hooks");

            if (role is ScriptFileRole.GameEvents or ScriptFileRole.SceneObject)
                AddSections(items, file, GameEvents.All, "Game events");

            // Другая секция в этом файле - ошибка контента
            if (role == ScriptFileRole.GameEvents)
                return items;

            items.Add(new SearchPopupItem("Section…", new ScriptSectionChoice { IsCustom = true })
            {
                Group = "Other",
                Note = "for call",
                Description = "Своя секция: выполняется командой call.",
            });
            return items;
        }

        private static void AddSections(
            List<SearchPopupItem> items,
            ScriptFile file,
            IEnumerable<ScriptSectionDeclaration> declarations,
            string group)
        {
            foreach (var declaration in declarations)
            {
                items.Add(new SearchPopupItem(declaration.Name, new ScriptSectionChoice { Section = declaration.Name })
                {
                    Group = group,
                    Description = declaration.Description,
                    DisabledReason = file.TryGetSection(declaration.Name, out _) ? AddedReason : null,
                });
            }
        }
    }
}
