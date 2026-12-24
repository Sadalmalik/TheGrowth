using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Cards;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Heroes;
using TheGrowth.Model.Entities;
using UnityEditor;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Все проверки конфига сущности - для валидатора контента и инспектора: вид, файл скрипта, компоненты (пустые и пропавшие
    /// типы, ключи - <see cref="ComponentChecks"/>), обязательные компоненты вида (<see cref="RequiredComponents"/>), теги
    /// (повторы, необъявленные), переменные (<see cref="EntityVariableSchema"/>), карты героев и способностей
    /// (<see cref="HeroChecks"/>), вид карты и механики (<see cref="CardVisualChecks"/>, <see cref="MechanicVisualChecks"/>),
    /// ссылки на конфиги (<see cref="ModelKindChecks"/>). ID проверяет <see cref="ContentValidator"/>.
    /// </summary>
    public static class EntityModelChecks
    {
        /// <param name="tags">Реестр тегов; null - теги не сверяются.</param>
        /// <param name="variables">Объявления переменных; null - переменные не проверяются.</param>
        /// <param name="scriptIds">ID файлов скриптов реестра; null - файл скрипта не проверяется.</param>
        public static List<ConfigProblem> Check(
            EntityModel model,
            TagCatalog tags = null,
            VariableCatalog variables = null,
            ICollection<string> scriptIds = null)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            var problems = new List<ConfigProblem>();
            if (!EntityKinds.IsDefined(model.Kind))
                problems.Add(CreateError($"unknown kind {(int)model.Kind}", EntityModelFields.Kind));

            CheckScript(model, scriptIds, problems);
            CheckComponents(model, problems);
            CheckTags(model, tags, problems);
            CheckVariables(model, variables, problems);
            problems.AddRange(HeroChecks.Check(model));
            problems.AddRange(CardVisualChecks.Check(model));
            problems.AddRange(MechanicVisualChecks.Check(model));
            problems.AddRange(ModelKindChecks.Check(model));
            return problems;
        }

        private static void CheckScript(EntityModel model, ICollection<string> scriptIds, List<ConfigProblem> problems)
        {
            var id = model.ScriptId;
            if (scriptIds == null || string.IsNullOrEmpty(id) || scriptIds.Contains(id))
                return;

            problems.Add(
                new ConfigProblem(
                    ContentErrorKind.InvalidScript,
                    $"script file '{id}' of the entity is not in the registry (run [TheGrowth]/Content/Rebuild Registry)",
                    EntityModelFields.Script));
        }

        private static void CheckComponents(EntityModel model, List<ConfigProblem> problems)
        {
            var missing = MissingComponentTool.Find(model);
            foreach (var error in ComponentChecks.Check(model))
            {
                var message = error.Message;
                if (missing.Contains(error.Index)
                    && MissingComponentTool.TryGetType(model, error.Index, out ManagedReferenceMissingType type))
                {
                    var name = MissingComponentTool.GetTypeName(type);
                    message = $"component type {name} ({type.assemblyName}) is missing: restore it or add [MovedFrom]";
                }

                var path = EntityModelFields.GetElementPath(EntityModelFields.Components, error.Index);
                problems.Add(CreateError(message, path));
            }

            foreach (var type in RequiredComponents.GetMissing(model))
            {
                var name = EntityModelEditing.GetDisplayName(type);
                problems.Add(
                    CreateError($"required component {name} of a {model.Kind.ToText()} is missing: add it with Add Component"));
            }
        }

        private static void CheckTags(EntityModel model, TagCatalog tags, List<ConfigProblem> problems)
        {
            for (var i = 0; i < model.Tags.Count; i++)
            {
                var message = TagPicker.GetError(model.Tags, i, tags);
                if (message == null)
                    continue;

                var path = EntityModelFields.GetElementPath(EntityModelFields.Tags, i);
                problems.Add(CreateError(message, path));
            }
        }

        // Строку с ошибкой отмечает таблица переменных
        private static void CheckVariables(EntityModel model, VariableCatalog variables, List<ConfigProblem> problems)
        {
            if (variables == null)
                return;

            foreach (var message in new EntityVariableSchema(model, variables).Errors)
                problems.Add(CreateError(message, EntityModelFields.Variables));
        }

        private static ConfigProblem CreateError(string message, string path = null)
        {
            return new ConfigProblem(ContentErrorKind.InvalidEntity, message, path);
        }

        // Для инспектора: Check без предупреждений и ошибка ID. Дубль ID виден только в валидаторе
        public static List<ConfigProblem> FindErrors(
            EntityModel model,
            TagCatalog tags,
            VariableCatalog variables,
            ICollection<string> scriptIds)
        {
            var errors = Check(model, tags, variables, scriptIds).Where(problem => !problem.IsWarning).ToList();
            if (ContentIdChecks.Check(model) is { } idError)
                errors.Insert(0, idError);

            return errors;
        }
    }
}
