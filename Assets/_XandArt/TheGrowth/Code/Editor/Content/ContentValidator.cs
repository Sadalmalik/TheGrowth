using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Cards;
using TheGrowth.EditorTools.Decks;
using TheGrowth.EditorTools.Entities;
using TheGrowth.EditorTools.Expeditions;
using TheGrowth.EditorTools.Graphs;
using TheGrowth.EditorTools.Heroes;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.EditorTools.Content
{
    /// <summary>
    /// Проверки контента: ID конфигов (пустой, не идентификатор, дубль в области ID), ID файлов скриптов,
    /// объявления переменных (<see cref="VariableCatalog"/>) и тегов (<see cref="TagCatalog"/>), графы полей локаций
    /// (граф помнит сцену локации, один граф - одна локация, данные графа - <see cref="GraphChecks"/>; предупреждение - шаг
    /// сеток не как в <see cref="FieldConfig"/>), пропавшие ссылки,
    /// конфиги и файлы скриптов проекта вне реестра, графы сцен локаций, на которые локация не ссылается, настройки поля
    /// (<see cref="FieldConfig"/> - ровно один в реестре проекта), ёмкость слотов (<see cref="SlotsConfig"/> - так же), конфиги
    /// сущностей (<see cref="EntityModelChecks"/>), карты героев и способностей (<see cref="HeroChecks"/>, с предупреждениями),
    /// вид конфигов сущностей в полях с <see cref="ModelKindAttribute"/> (<see cref="ModelKindChecks"/>), типы компонентов
    /// сущностей (только в проекте), файлы скриптов сущностей (свойства - только в файлах сущностей), секции файла игровых
    /// событий <c>Game.script</c> (только события <see cref="GameEvents"/>),
    /// разбор файлов скриптов (только в проекте, если остальных ошибок нет), колоды и раскладка
    /// локаций (<see cref="DeckChecks"/>: строки колоды, клетка <c>PlayerSpawn</c>; предупреждения <c>SpawnSlot</c> - только
    /// для контента без ошибок), пресеты экспедиции (<see cref="ExpeditionPresetChecks"/>, предупреждения). Сцены не
    /// открываются. Ошибки и предупреждения (<see cref="ContentError.IsWarning"/>) - списком (для тестов и pre-build),
    /// <see cref="Log"/> выводит их в консоль с выделением ассета.
    /// </summary>
    public static class ContentValidator
    {
        public const string ProjectFolder = "Assets";

        private const string NotInRegistryHint = "content must be under " + ContentRegistryBuilder.ContentRoot + "; run [TheGrowth]/Content/Rebuild Registry";

        /// <summary>
        /// Проверка списков реестра без обращения к проекту. <paramref name="isComplete"/> - списки содержат весь контент
        /// проекта (реестр проекта): обязательные конфиги (<see cref="FieldConfig"/>) должны быть; без него проверяются только
        /// лишние (тестовые реестры содержат часть контента).
        /// </summary>
        public static List<ContentError> Validate(
            IReadOnlyList<ContentAsset> assets,
            IReadOnlyList<ScriptFileEntry> scripts,
            bool isComplete = false)
        {
            var errors = new List<ContentError>();
            assets ??= Array.Empty<ContentAsset>();
            ValidateAssets(assets, errors);
            ValidateScripts(scripts ?? Array.Empty<ScriptFileEntry>(), errors);
            var variables = new VariableCatalog(assets.OfType<VariableDeclarations>());
            ValidateVariables(variables, errors);
            var tags = new TagCatalog(assets.OfType<TagDeclarations>());
            ValidateTags(tags, errors);
            ValidateGraphs(assets, tags, errors);
            ValidateSingle<FieldConfig>(
                assets,
                isComplete,
                ContentErrorKind.InvalidFieldConfig,
                "[Game]/Field Config",
                errors);
            ValidateSingle<SlotsConfig>(
                assets,
                isComplete,
                ContentErrorKind.InvalidSlotsConfig,
                "[Game]/Slots Config",
                errors);
            ValidateSingle<CardViewConfig>(
                assets,
                isComplete,
                ContentErrorKind.InvalidCardViewConfig,
                "[Game]/Card View Config",
                errors);
            ValidateCardViewConfigs(assets, isComplete, errors);
            ValidateEntities(assets, tags, variables, errors);
            ValidateHeroes(assets, errors);
            ValidateVisuals(assets, isComplete, errors);
            ValidateEntityScripts(assets, scripts ?? Array.Empty<ScriptFileEntry>(), errors);
            ValidateGameScript(scripts ?? Array.Empty<ScriptFileEntry>(), errors);
            ValidateModelKinds(assets, errors);
            ValidateDecks(assets, errors);
            ValidatePresets(assets, errors);
            if (CountErrors(errors) == 0)
                ValidateSpawnSlots(assets, scripts ?? Array.Empty<ScriptFileEntry>(), errors);

            return errors;
        }

        /// <summary>
        /// <see cref="Validate"/> по спискам реестра и поиск в <paramref name="searchFolder"/> конфигов и файлов
        /// скриптов, которых в реестре нет (лежат вне папки контента или реестр устарел). Реестр проекта
        /// (<see cref="ContentRegistryBuilder.RegistryPath"/>) проверяется как полный: обязательные конфиги должны быть.
        /// </summary>
        public static List<ContentError> ValidateProject(ContentRegistry registry, string searchFolder = ProjectFolder)
        {
            if (registry == null)
                throw new ArgumentNullException(nameof(registry));

            bool isProjectRegistry = AssetDatabase.GetAssetPath(registry) == ContentRegistryBuilder.RegistryPath;
            var errors = Validate(registry.Assets, registry.Scripts, isProjectRegistry);
            if (CountErrors(errors) == 0)
                ValidateScriptTexts(registry, errors);

            var known = new HashSet<Object>(registry.Assets.Where(asset => asset != null));
            foreach (var asset in ContentRegistryBuilder.FindContentAssets(searchFolder))
            {
                if (!known.Contains(asset))
                    errors.Add(
                        Error(
                            ContentErrorKind.NotInRegistry,
                            asset,
                            $"{Describe(asset)} is not in content registry '{GetPath(registry)}' ({NotInRegistryHint})"));
            }

            var knownScripts = new HashSet<Object>(
                registry.Scripts.Where(entry => entry.Text != null).Select(entry => (Object)entry.Text));
            foreach (var path in ContentRegistryBuilder.FindScriptPaths(searchFolder))
            {
                var text = AssetDatabase.LoadMainAssetAtPath(path);
                if (text == null || !knownScripts.Contains(text))
                    errors.Add(
                        new ContentError(
                            ContentErrorKind.NotInRegistry,
                            path,
                            $"script file is not in content registry '{GetPath(registry)}' ({NotInRegistryHint})",
                            text));
            }

            ValidateUnusedGraphs(registry, searchFolder, errors);
            foreach (var message in EntityModelEditing.CheckComponentTypes(EntityModelEditing.FindComponentTypes()))
                errors.Add(new ContentError(ContentErrorKind.InvalidComponentType, "<code>", message, null));

            return errors;
        }

        public static void Log(IReadOnlyList<ContentError> errors)
        {
            foreach (var error in errors)
            {
                if (error.IsWarning)
                    Debug.LogWarning($"[Content] {error}", error.Context);
                else
                    Debug.LogError($"[Content] {error}", error.Context);
            }
        }

        // Число ошибок без предупреждений
        public static int CountErrors(IReadOnlyList<ContentError> errors)
        {
            return errors.Count(error => !error.IsWarning);
        }

#region Checks

        private static void ValidateAssets(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            var byScope = new Dictionary<(Type, string), List<ContentAsset>>();
            for (var i = 0; i < assets.Count; i++)
            {
                var asset = assets[i];
                if (asset == null)
                {
                    errors.Add(
                        new ContentError(
                            ContentErrorKind.MissingAsset,
                            $"<registry entry {i}>",
                            "content asset is missing (deleted or not imported)",
                            null));
                    continue;
                }

                if (string.IsNullOrEmpty(asset.Id))
                {
                    errors.Add(Error(ContentErrorKind.EmptyId, asset, $"{asset.GetType().Name} has empty id"));
                    continue;
                }

                if (!ContentAsset.IsValidId(asset.Id))
                {
                    errors.Add(Error(
                        ContentErrorKind.InvalidId,
                        asset,
                        $"{asset.GetType().Name} id '{asset.Id}' is not an identifier (letters, digits, '_', not starting with a digit)"));
                    continue;
                }

                var key = (ContentAsset.GetIdScope(asset.GetType()), asset.Id);
                if (!byScope.TryGetValue(key, out var group))
                    byScope.Add(key, group = new List<ContentAsset>());

                group.Add(asset);
            }

            foreach (var pair in byScope)
            {
                var group = pair.Value;
                if (group.Count < 2)
                    continue;

                foreach (var asset in group)
                {
                    var others = string.Join(", ", group.Where(other => other != asset).Select(GetPath));
                    errors.Add(
                        Error(
                            ContentErrorKind.DuplicateId,
                            asset,
                            $"duplicate {pair.Key.Item1.Name} id '{asset.Id}' (also: {others})"));
                }
            }
        }

        private static void ValidateScripts(IReadOnlyList<ScriptFileEntry> scripts, List<ContentError> errors)
        {
            var byId = new Dictionary<string, List<ScriptFileEntry>>(StringComparer.Ordinal);
            foreach (var entry in scripts)
            {
                if (entry.Text == null)
                {
                    errors.Add(
                        new ContentError(
                            ContentErrorKind.MissingScriptText,
                            $"<script {entry}>",
                            "script file text asset is missing",
                            null));
                    continue;
                }

                if (!ScriptSyntax.IsIdentifier(entry.Id))
                {
                    errors.Add(Error(
                        ContentErrorKind.InvalidScriptId,
                        entry.Text,
                        $"script file id '{entry.Id}' is not an identifier (letters, digits, '_', not starting with a digit): scripts can't reference it"));
                    continue;
                }

                if (!byId.TryGetValue(entry.Id, out var group))
                    byId.Add(entry.Id, group = new List<ScriptFileEntry>());

                group.Add(entry);
            }

            foreach (var group in byId.Values)
            {
                if (group.Count < 2)
                    continue;

                foreach (var entry in group)
                {
                    var others = string.Join(
                        ", ",
                        group.Where(other => other.Text != entry.Text).Select(other => GetPath(other.Text)));
                    errors.Add(
                        Error(
                            ContentErrorKind.DuplicateScriptId,
                            entry.Text,
                            $"duplicate script file id '{entry.Id}' (also: {others})"));
                }
            }
        }

        private static void ValidateVariables(VariableCatalog catalog, List<ContentError> errors)
        {
            foreach (var error in catalog.Errors)
            {
                var message = string.IsNullOrEmpty(error.Variable)
                    ? error.Message
                    : $"variable '{error.Variable}': {error.Message}";
                errors.Add(Error(ContentErrorKind.InvalidVariable, error.Source, message));
            }
        }

        private static void ValidateTags(TagCatalog catalog, List<ContentError> errors)
        {
            foreach (var error in catalog.Errors)
            {
                var message = string.IsNullOrEmpty(error.Tag) ? error.Message : $"tag '{error.Tag}': {error.Message}";
                errors.Add(Error(ContentErrorKind.InvalidTag, error.Source, message));
            }
        }

        // Граф локации: помнит ее сцену, не принадлежит другой локации, данные целы, теги слотов объявлены, шаг сеток - общий
        private static void ValidateGraphs(
            IReadOnlyList<ContentAsset> assets,
            TagCatalog tags,
            List<ContentError> errors)
        {
            var fieldConfig = assets.OfType<FieldConfig>().FirstOrDefault(config => config != null);
            var owners = new Dictionary<GraphModel, LocationModel>();
            foreach (var location in assets.OfType<LocationModel>())
            {
                var graph = location.Graph;
                if (graph == null)
                    continue;

                if (owners.TryGetValue(graph, out var owner))
                {
                    errors.Add(
                        Error(
                            ContentErrorKind.InvalidGraph,
                            location,
                            $"graph '{GetPath(graph)}' is also the graph of {Describe(owner)}"));
                    continue;
                }

                owners.Add(graph, location);
                if (graph.SceneName != location.SceneName)
                {
                    errors.Add(Error(
                        ContentErrorKind.InvalidGraph,
                        location,
                        $"graph '{GetPath(graph)}' belongs to scene '{graph.SceneName}', the location scene is '{location.SceneName}' (open the location scene and save it)"));
                }

                foreach (var message in GraphChecks.Check(graph, tags))
                    errors.Add(Error(ContentErrorKind.InvalidGraph, graph, message));

                var stepWarning = fieldConfig != null ? GraphChecks.CheckGridStep(graph, fieldConfig.GridStep) : null;
                if (stepWarning != null)
                    errors.Add(
                        new ContentError(ContentErrorKind.InvalidGraph, GetPath(graph), stepWarning, graph, isWarning: true));

                foreach (var message in ModelKindChecks.Check(graph))
                    errors.Add(Error(ContentErrorKind.WrongModelKind, graph, message));
            }
        }

        /// <summary>
        /// Конфиг, который должен быть один на проект (настройки поля, ёмкость слотов): несколько - ошибка у каждого; ни одного в
        /// полном реестре - ошибка.
        /// </summary>
        private static void ValidateSingle<T>(
            IReadOnlyList<ContentAsset> assets,
            bool isComplete,
            ContentErrorKind kind,
            string menu,
            List<ContentError> errors)
            where T : ContentAsset
        {
            var configs = assets.OfType<T>().ToList();
            if (configs.Count == 0 && isComplete)
            {
                errors.Add(new ContentError(
                    kind,
                    ContentRegistryBuilder.RegistryPath,
                    $"no {typeof(T).Name} in the project: create one ({menu}) under {ContentRegistryBuilder.ContentRoot}/Content",
                    null));
                return;
            }

            if (configs.Count < 2)
                return;

            foreach (var config in configs)
            {
                var others = string.Join(", ", configs.Where(other => other != config).Select(GetPath));
                errors.Add(
                    Error(
                        kind,
                        config,
                        $"more than one {typeof(T).Name} in the project, one is allowed (also: {others})"));
            }
        }

        // Без префаба или набора анимаций карты не показываются
        private static void ValidateCardViewConfigs(
            IReadOnlyList<ContentAsset> assets,
            bool isComplete,
            List<ContentError> errors)
        {
            if (!isComplete)
                return;

            foreach (var config in assets.OfType<CardViewConfig>())
            {
                if (config.Prefab == null)
                    errors.Add(Error(ContentErrorKind.InvalidCardViewConfig, config, "no card view prefab"));

                if (config.Animations == null)
                    errors.Add(Error(ContentErrorKind.InvalidCardViewConfig, config, "no card animation set"));
            }
        }

        // Конфиги сущностей: вид, компоненты, обязательные компоненты вида, теги, переменные
        private static void ValidateEntities(
            IReadOnlyList<ContentAsset> assets,
            TagCatalog tags,
            VariableCatalog variables,
            List<ContentError> errors)
        {
            foreach (var model in assets.OfType<EntityModel>())
            {
                foreach (var message in EntityModelChecks.Check(model, tags, variables))
                    errors.Add(Error(ContentErrorKind.InvalidEntity, model, message));
            }
        }

        // Карты героев и способностей: ошибки и предупреждения HeroChecks
        private static void ValidateHeroes(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            foreach (var model in assets.OfType<EntityModel>())
            {
                foreach (var (message, isWarning) in HeroChecks.Check(model))
                    errors.Add(
                        new ContentError(ContentErrorKind.InvalidHero, GetPath(model), message, model, isWarning));
            }
        }

        // Предупреждения - только в реестре проекта: тестовые сущности обычно без вида
        private static void ValidateVisuals(
            IReadOnlyList<ContentAsset> assets,
            bool isComplete,
            List<ContentError> errors)
        {
            foreach (var model in assets.OfType<EntityModel>())
            {
                foreach (var (message, isWarning) in CardVisualChecks.Check(model).Concat(MechanicVisualChecks.Check(model)))
                {
                    if (!isWarning || isComplete)
                        errors.Add(new ContentError(ContentErrorKind.InvalidVisual, GetPath(model), message, model, isWarning));
                }
            }
        }

        /// <summary>
        /// Разбор файлов скриптов реестра, в том числе незаданные параметры. Контент должен быть без ошибок: пропавшие конфиги,
        /// переменные и теги дали бы ложные ошибки в скриптах.
        /// </summary>
        private static void ValidateScriptTexts(ContentRegistry registry, List<ContentError> errors)
        {
            var language = ScriptImportValidator.GetRegistry(out string languageError);
            if (language == null)
            {
                errors.Add(new ContentError(ContentErrorKind.InvalidScript, "<code>", languageError, null));
                return;
            }

            var parser = new ScriptParser(
                language,
                new ContentScriptResolver(registry),
                new VariableScriptResolver(VariableCatalog.FromContent(registry)));
            foreach (var entry in registry.Scripts)
            {
                foreach (var error in parser.Parse(entry.Id, entry.Kind, entry.Text.text).Errors)
                    errors.Add(Error(ContentErrorKind.InvalidScript, entry.Text, $"line {error.Line}: {error.Message}"));
            }
        }

        /// <summary>
        /// Файлы скриптов сущностей: файл конфига есть в реестре; свойства (<c>Имя -> [...]</c>) - только в файлах, привязанных
        /// к сущностям (<see cref="EntityModel.ScriptId"/>).
        /// </summary>
        private static void ValidateEntityScripts(
            IReadOnlyList<ContentAsset> assets,
            IReadOnlyList<ScriptFileEntry> scripts,
            List<ContentError> errors)
        {
            var bound = new HashSet<string>(StringComparer.Ordinal);
            var known = new HashSet<string>(scripts.Select(entry => entry.Id), StringComparer.Ordinal);
            foreach (var model in assets.OfType<EntityModel>())
            {
                if (string.IsNullOrEmpty(model.ScriptId))
                    continue;

                bound.Add(model.ScriptId);
                if (!known.Contains(model.ScriptId))
                    errors.Add(
                        Error(
                            ContentErrorKind.InvalidScript,
                            model,
                            $"script file '{model.ScriptId}' of the entity is not in the registry (run [TheGrowth]/Content/Rebuild Registry)"));
            }

            foreach (var entry in scripts)
            {
                if (entry.Text == null || entry.Kind != ScriptFileKind.Script || bound.Contains(entry.Id))
                    continue;

                foreach (var (name, line) in FindProperties(entry.Text.text))
                {
                    errors.Add(Error(
                        ContentErrorKind.InvalidScript,
                        entry.Text,
                        $"line {line}: property '{name}' is allowed only in a script file of an entity ('<entity asset name>.script' next to the asset)"));
                }
            }
        }

        // Секции файла игровых событий (GameEvents.ScriptId) - только известные события GameEvents
        private static void ValidateGameScript(IReadOnlyList<ScriptFileEntry> scripts, List<ContentError> errors)
        {
            foreach (var entry in scripts)
            {
                if (entry.Text == null || entry.Kind != ScriptFileKind.Script || entry.Id != GameEvents.ScriptId)
                    continue;

                foreach (var (name, line) in FindSections(entry.Text.text))
                {
                    if (GameEvents.IsKnown(name))
                        continue;

                    var knownEvents = string.Join(", ", GameEvents.All.Select(known => known.Name));
                    errors.Add(Error(
                        ContentErrorKind.InvalidScript,
                        entry.Text,
                        $"line {line}: unknown game event section '{name}' (game events: {knownEvents})"));
                }
            }
        }

        // Заголовки секций файла: нулевой отступ, Имя: (ScriptSyntax.TryGetSectionName)
        private static IEnumerable<(string Name, int Line)> FindSections(string text)
        {
            var lines = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (ScriptSyntax.TryGetSectionName(lines[i].TrimStart('﻿').TrimEnd(), out var name))
                    yield return (name, i + 1);
            }
        }

        // Строки-свойства файла: нулевой отступ, Имя -> (ScriptSyntax.TryGetPropertyName)
        private static IEnumerable<(string Name, int Line)> FindProperties(string text)
        {
            var lines = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (ScriptSyntax.TryGetPropertyName(lines[i].TrimStart('﻿').TrimEnd(), out var name))
                    yield return (name, i + 1);
            }
        }

        // Ссылки на конфиги сущностей в полях с ModelKindAttribute: вид конфига подходит полю
        private static void ValidateModelKinds(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            foreach (var asset in assets)
            {
                if (asset == null)
                    continue;

                foreach (var message in ModelKindChecks.Check(asset))
                    errors.Add(Error(ContentErrorKind.WrongModelKind, asset, message));
            }
        }

        /// <summary>
        /// Строки колод; локации с колодой: поле есть, в графе есть клетка героя; предупреждение - локация экспедиции с полем без
        /// колоды.
        /// </summary>
        private static void ValidateDecks(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            foreach (var deck in assets.OfType<DeckModel>())
            {
                foreach (var error in DeckChecks.CheckDeck(deck))
                    errors.Add(Error(ContentErrorKind.InvalidDeck, deck, error.ToString()));
            }

            foreach (var location in assets.OfType<LocationModel>())
            {
                foreach (var message in DeckChecks.CheckField(location))
                    errors.Add(Error(ContentErrorKind.InvalidDeal, location, message));

                foreach (var message in DeckChecks.CheckDeckWarnings(location))
                    errors.Add(
                        new ContentError(ContentErrorKind.InvalidDeal, GetPath(location), message, location, true));
            }
        }

        private static void ValidatePresets(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            var capacity = SlotsConfig.GetHandCapacity(assets.OfType<SlotsConfig>());
            foreach (var preset in assets.OfType<ExpeditionPreset>())
                AddPresetWarnings(preset, ExpeditionPresetChecks.Check(preset, capacity), errors);

            foreach (var location in assets.OfType<LocationModel>())
                AddPresetWarnings(location, ExpeditionPresetChecks.CheckLocation(location), errors);
        }

        private static void AddPresetWarnings(ContentAsset asset, List<string> warnings, List<ContentError> errors)
        {
            foreach (var message in warnings)
                errors.Add(new ContentError(ContentErrorKind.InvalidPreset, GetPath(asset), message, asset, isWarning: true));
        }

        // Наборы SpawnSlot карт колод на пустом поле локации (предупреждения)
        private static void ValidateSpawnSlots(
            IReadOnlyList<ContentAsset> assets,
            IReadOnlyList<ScriptFileEntry> scripts,
            List<ContentError> errors)
        {
            var language = ScriptImportValidator.GetRegistry(out _);
            foreach (var (location, message) in DeckChecks.CheckSpawnSlots(assets, scripts, language))
                errors.Add(new ContentError(ContentErrorKind.InvalidDeal, GetPath(location), message, location, true));
        }

        // Граф сцены локации есть в проекте, а локация ссылается на другой граф или ни на какой
        private static void ValidateUnusedGraphs(
            ContentRegistry registry,
            string searchFolder,
            List<ContentError> errors)
        {
            var locations = registry.Assets.OfType<LocationModel>().ToList();
            var used = new HashSet<GraphModel>(
                locations.Where(location => location.Graph != null).Select(location => location.Graph));
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(GraphModel), new[] { searchFolder }))
            {
                var graph = AssetDatabase.LoadAssetAtPath<GraphModel>(AssetDatabase.GUIDToAssetPath(guid));
                if (graph == null || used.Contains(graph) || string.IsNullOrEmpty(graph.SceneName))
                    continue;

                var location = locations.Find(item => item.SceneName == graph.SceneName);
                if (location != null)
                {
                    errors.Add(Error(
                        ContentErrorKind.InvalidGraph,
                        graph,
                        $"graph of scene '{graph.SceneName}' is not referenced by {Describe(location)} (open the location scene and save it)"));
                }
            }
        }

#endregion


#region Helpers

        private static ContentError Error(ContentErrorKind kind, Object asset, string message)
        {
            return new ContentError(kind, GetPath(asset), message, asset);
        }

        private static string Describe(ContentAsset asset)
        {
            return string.IsNullOrEmpty(asset.Id) ? asset.GetType().Name : $"{asset.GetType().Name} '{asset.Id}'";
        }

        // Путь ассета; объект в памяти - &lt;memory:имя&gt;
        public static string GetPath(Object asset)
        {
            if (asset == null)
                return "<missing>";

            var path = AssetDatabase.GetAssetPath(asset);
            return string.IsNullOrEmpty(path) ? $"<memory:{asset.name}>" : path;
        }

#endregion
    }
}
