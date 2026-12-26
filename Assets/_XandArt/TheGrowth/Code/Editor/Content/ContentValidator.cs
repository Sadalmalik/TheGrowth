using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Decks;
using TheGrowth.EditorTools.Entities;
using TheGrowth.EditorTools.Expeditions;
using TheGrowth.EditorTools.Graphs;
using TheGrowth.EditorTools.Locations;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Locations;
using TheGrowth.Model.SceneObjects;
using TheGrowth.Model.Slots;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.Slots;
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
    /// (<see cref="FieldConfig"/> - ровно один в реестре проекта), ёмкость слотов (<see cref="SlotsConfig"/> - так же), камеры
    /// локаций (<see cref="LocationViewConfig"/> - так же, камера с местом объектов экрана для каждого
    /// типа локации; предупреждение - у экспедиции нет слота руки), стартовая локация (<see cref="GameConfig"/> - хаб),
    /// конфиги сущностей (<see cref="EntityModelChecks"/>, с предупреждениями),
    /// вид конфигов сущностей в полях с <see cref="ModelKindAttribute"/> (<see cref="ModelKindChecks"/>), типы компонентов
    /// сущностей (только в проекте), файлы скриптов сущностей (свойства - только в файлах сущностей), секции файла игровых
    /// событий <c>Game.script</c> (только события <see cref="GameEvents"/>),
    /// разбор файлов скриптов (только в проекте, если остальных ошибок нет), колоды и раскладка
    /// локаций (<see cref="DeckChecks"/>: строки колоды, клетка <c>PlayerSpawn</c>; предупреждения <c>SpawnSlot</c> - только
    /// для контента без ошибок), пресеты экспедиции (<see cref="ExpeditionPresetChecks"/>, предупреждения); только в проекте -
    /// сцены локаций (<see cref="LocationSceneChecks"/>): области, вьюхи объектов, экран старта экспедиции, имена областей в
    /// командах <c>enter area</c> и мест в командах <c>place</c>. Открытые сцены не меняются. Ошибки и предупреждения
    /// (<see cref="ContentError.IsWarning"/>) - списком (для тестов и pre-build), <see cref="Log"/> выводит их в консоль с
    /// выделением ассета.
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
            scripts ??= Array.Empty<ScriptFileEntry>();
            ValidateAssets(assets, errors);
            ValidateScripts(scripts, errors);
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
            ValidateSingle<LocationViewConfig>(
                assets,
                isComplete,
                ContentErrorKind.InvalidLocationViewConfig,
                "[Game]/Location View Config",
                errors);
            ValidateLocationViewConfigs(assets, errors);
            ValidateGameConfigs(assets, errors);
            ValidateEntities(assets, tags, variables, scripts, isComplete, errors);
            ValidateEntityScripts(assets, scripts, errors);
            ValidateGameScript(assets, scripts, errors);
            ValidateModelKinds(assets, errors);
            ValidateDecks(assets, errors);
            ValidatePresets(assets, errors);
            if (isComplete)
                ValidateLocationPictures(assets, errors);

            if (CountErrors(errors) == 0)
                ValidateSpawnSlots(assets, scripts, errors);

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
            bool canParseScripts = CountErrors(errors) == 0;
            var scenes = ValidateScenes(registry, errors);
            if (canParseScripts)
                ValidateScriptTexts(registry, scenes, errors);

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

                if (ContentIdChecks.Check(asset) is { } idError)
                {
                    errors.Add(Error(asset, idError));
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

                foreach (var problem in ModelKindChecks.Check(graph))
                    errors.Add(Error(graph, problem));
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

        // Без камеры в локацию этого типа не войти
        private static void ValidateLocationViewConfigs(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            foreach (var config in assets.OfType<LocationViewConfig>())
            {
                foreach (LocationType type in Enum.GetValues(typeof(LocationType)))
                {
                    var entries = config.Entries.Where(entry => entry.Type == type).ToList();
                    if (entries.Count > 1)
                    {
                        errors.Add(Error(
                            ContentErrorKind.InvalidLocationViewConfig,
                            config,
                            $"more than one entry for {type} locations"));
                    }
                    else if (entries.Count == 0 || entries[0].Camera == null)
                    {
                        errors.Add(Error(
                            ContentErrorKind.InvalidLocationViewConfig,
                            config,
                            $"no camera prefab for {type} locations"));
                    }
                    else if (CameraAreaChecks.CheckScreenNode(entries[0].Camera) is { } nodeError)
                    {
                        errors.Add(Error(
                            ContentErrorKind.InvalidLocationViewConfig,
                            config,
                            $"{type} locations: {nodeError}"));
                    }
                    else if (type == LocationType.Expedition && !HasHand(entries[0].Screen))
                    {
                        errors.Add(new ContentError(
                            ContentErrorKind.InvalidLocationViewConfig,
                            GetPath(config),
                            $"screen objects for {type} locations have no {nameof(SlotView)} of slot '{SlotIds.Hand}'",
                            config,
                            isWarning: true));
                    }
                }
            }
        }

        // Новая игра начинается в хабе: в экспедицию без героя не войти, и OnGameStarted там не вызывается
        private static void ValidateGameConfigs(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            foreach (var config in assets.OfType<GameConfig>())
            {
                var location = config.StartLocation;
                if (location == null)
                {
                    errors.Add(Error(ContentErrorKind.InvalidGameConfig, config, "no start location"));
                }
                else if (location.Type != LocationType.Hub)
                {
                    errors.Add(
                        Error(
                            ContentErrorKind.InvalidGameConfig,
                            config,
                            $"start location {Describe(location)} is not a hub"));
                }
            }
        }

        private static bool HasHand(GameObject screen)
        {
            return screen != null
                && screen.GetComponentsInChildren<SlotView>(includeInactive: true).Any(view => view.SlotId == SlotIds.Hand);
        }

        // Конфиги сущностей. Предупреждения о виде - только в реестре проекта: тестовые сущности обычно без вида
        private static void ValidateEntities(
            IReadOnlyList<ContentAsset> assets,
            TagCatalog tags,
            VariableCatalog variables,
            IReadOnlyList<ScriptFileEntry> scripts,
            bool isComplete,
            List<ContentError> errors)
        {
            var scriptIds = new HashSet<string>(scripts.Select(entry => entry.Id), StringComparer.Ordinal);
            foreach (var model in assets.OfType<EntityModel>())
            {
                foreach (var problem in EntityModelChecks.Check(model, tags, variables, scriptIds))
                {
                    if (isComplete || problem is not { Kind: ContentErrorKind.InvalidVisual, IsWarning: true })
                        errors.Add(Error(model, problem));
                }
            }
        }

        /// <summary>
        /// Разбор файлов скриптов реестра, в том числе незаданные параметры, имена областей и мест объектов, места открываемых
        /// локаций в сценах (<paramref name="scenes"/>; null - сцены не проверялись). Контент должен быть без ошибок: пропавшие
        /// конфиги, переменные и теги дали бы ложные ошибки в скриптах.
        /// </summary>
        private static void ValidateScriptTexts(
            ContentRegistry registry,
            IReadOnlyList<LocationSceneReport> scenes,
            List<ContentError> errors)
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
            var areas = scenes?.SelectMany(scene => scene.Areas).ToHashSet();
            var places = scenes?.SelectMany(scene => scene.Places).ToHashSet();
            var startLocations = scenes?.SelectMany(scene => scene.StartLocations).ToHashSet();
            var clickScripts = new HashSet<string>();
            foreach (var entry in registry.Scripts)
            {
                var result = parser.Parse(entry.Id, entry.Kind, entry.Text.text);
                foreach (var error in result.Errors)
                    errors.Add(Error(ContentErrorKind.InvalidScript, entry.Text, $"line {error.Line}: {error.Message}"));

                if (result.File.TryGetSection(SceneObjectHooks.OnClicked, out _))
                    clickScripts.Add(entry.Id);

                if (scenes == null)
                    continue;

                foreach (var command in FindUnknownAreas(result.File, language, areas))
                    errors.Add(Error(
                        ContentErrorKind.InvalidScript,
                        entry.Text,
                        $"line {command.Location.Line}: no location scene has area '{command.Area}'"));

                foreach (var command in FindUnknownPlaces(result.File, language, places))
                    errors.Add(Error(
                        ContentErrorKind.InvalidScript,
                        entry.Text,
                        $"line {command.Location.Line}: no view of the scene object has place '{command.Place}'"));

                foreach (var command in FindLocationsWithoutPlace(result.File, language, startLocations))
                    errors.Add(Error(
                        ContentErrorKind.InvalidScript,
                        entry.Text,
                        $"line {command.Location.Line}: no location scene has a place for location '{command.Model.Id}'"));

                ValidateClickable(result.File, entry.Id, scenes, errors);
            }

            if (scenes != null)
                ValidateExits(clickScripts, scenes, errors);
        }

        // Отмена нажимает выход области: без секции клика она использована, а игрок остается на месте
        private static void ValidateExits(
            ICollection<string> clickScripts,
            IReadOnlyList<LocationSceneReport> scenes,
            List<ContentError> errors)
        {
            foreach (var report in scenes)
            {
                foreach (var (_, name) in report.Exits.Where(exit => !clickScripts.Contains(exit.Model.ScriptId)))
                    errors.Add(Error(
                        ContentErrorKind.InvalidSceneObject,
                        AssetDatabase.LoadAssetAtPath<SceneAsset>(report.ScenePath),
                        $"area exit '{name}' has no {SceneObjectHooks.OnClicked} in its script"));
            }
        }

        // Секция клика есть, а нажать не на что
        private static void ValidateClickable(
            ScriptFile file,
            string scriptId,
            IReadOnlyList<LocationSceneReport> scenes,
            List<ContentError> errors)
        {
            if (!file.TryGetSection(SceneObjectHooks.OnClicked, out _))
                return;

            foreach (var report in scenes)
            {
                foreach (var (_, name) in report.NotClickable.Where(item => item.Model.ScriptId == scriptId))
                    errors.Add(Error(
                        ContentErrorKind.InvalidSceneObject,
                        AssetDatabase.LoadAssetAtPath<SceneAsset>(report.ScenePath),
                        $"scene object view '{name}' has {SceneObjectHooks.OnClicked} in its script, but no collider"));
            }
        }

        // Команды с именем области, которой нет; незаданное имя - ошибка разбора
        internal static IEnumerable<EnterAreaCommand> FindUnknownAreas(
            ScriptFile file,
            ScriptRegistry language,
            ICollection<string> areas)
        {
            return file.Sections
                .SelectMany(section => ScriptCommandTool.GetAll(language, section.Commands))
                .OfType<EnterAreaCommand>()
                .Where(command => command.Area != null && !areas.Contains(command.Area));
        }

        // Команды открывают локацию, которую игрок не увидит на экране старта; незаданная локация - ошибка разбора
        internal static IEnumerable<OpenLocationCommand> FindLocationsWithoutPlace(
            ScriptFile file,
            ScriptRegistry language,
            ICollection<LocationModel> locations)
        {
            return file.Sections
                .SelectMany(section => ScriptCommandTool.GetAll(language, section.Commands))
                .OfType<OpenLocationCommand>()
                .Where(command => command.Model != null && !locations.Contains(command.Model));
        }

        /// <summary>
        /// Команды с местом, которого нет у вьюх объекта: объект пропал бы без ошибки. Объект задан не конфигом - места вьюх
        /// всех объектов. Пустое место допустимо, незаданное - ошибка разбора.
        /// </summary>
        internal static IEnumerable<PlaceSceneObject> FindUnknownPlaces(
            ScriptFile file,
            ScriptRegistry language,
            ICollection<(EntityModel Model, string Place)> places)
        {
            return file.Sections
                .SelectMany(section => ScriptCommandTool.GetAll(language, section.Commands))
                .OfType<PlaceSceneObject>()
                .Where(command => !string.IsNullOrEmpty(command.Place) && !HasPlace(command, places));
        }

        private static bool HasPlace(PlaceSceneObject command, ICollection<(EntityModel Model, string Place)> places)
        {
            return command.Target is SceneObjectEvaluator { Model: { } model }
                ? places.Contains((model, command.Place))
                : places.Any(item => item.Place == command.Place);
        }

        // Сцены всех локаций, каждая открывается один раз; во время игры их не открыть - null
        private static List<LocationSceneReport> ValidateScenes(ContentRegistry registry, List<ContentError> errors)
        {
            if (EditorApplication.isPlaying)
                return null;

            var tags = new TagCatalog(registry.Assets.OfType<TagDeclarations>());
            var reports = new List<LocationSceneReport>();
            var views = registry.Assets.OfType<LocationViewConfig>().SelectMany(config => config.Entries).ToList();
            foreach (var locations in registry.Assets.OfType<LocationModel>().GroupBy(location => location.SceneName))
            {
                var cameras = locations
                    .Select(location => views.Find(view => view.Type == location.Type)?.Camera)
                    .Distinct()
                    .ToArray();
                var report = LocationSceneChecks.CheckScene(locations.Key, cameras);
                if (report == null)
                    continue;

                reports.Add(report);
                var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(report.ScenePath);
                errors.AddRange(
                    report.AreaErrors.Select(message => Error(ContentErrorKind.InvalidArea, scene, message)));
                errors.AddRange(
                    report.ObjectErrors.Select(message => Error(ContentErrorKind.InvalidSceneObject, scene, message)));
                foreach (var (tag, name) in report.DeckTags.Where(item => !tags.Contains(item.Tag)))
                    errors.Add(Error(
                        ContentErrorKind.InvalidSceneObject,
                        scene,
                        $"location deck view '{name}': tag '{tag}' is not declared"));
            }

            return reports;
        }

        /// <summary>
        /// Свойства (<c>Имя -> [...]</c>) - только в файлах скриптов, привязанных к сущностям (<see cref="EntityModel.ScriptId"/>),
        /// кроме объектов сцены.
        /// </summary>
        private static void ValidateEntityScripts(
            IReadOnlyList<ContentAsset> assets,
            IReadOnlyList<ScriptFileEntry> scripts,
            List<ContentError> errors)
        {
            foreach (var entry in scripts)
            {
                if (entry.Text == null || entry.Kind != ScriptFileKind.Script)
                    continue;

                if (ScriptFileRoleTool.GetRole(assets, entry.Id, entry.Kind) == ScriptFileRole.Entity)
                    continue;

                foreach (var (name, line) in FindProperties(entry.Text.text))
                {
                    errors.Add(Error(
                        ContentErrorKind.InvalidScript,
                        entry.Text,
                        $"line {line}: property '{name}' is allowed only in a script file of an entity ('<entity asset name>.script' next to the asset), except scene objects"));
                }
            }
        }

        // Секции файла игровых событий (GameEvents.ScriptId) - только известные события GameEvents
        private static void ValidateGameScript(
            IReadOnlyList<ContentAsset> assets,
            IReadOnlyList<ScriptFileEntry> scripts,
            List<ContentError> errors)
        {
            foreach (var entry in scripts)
            {
                if (entry.Text == null
                    || ScriptFileRoleTool.GetRole(assets, entry.Id, entry.Kind) != ScriptFileRole.GameEvents)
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
        internal static IEnumerable<(string Name, int Line)> FindSections(string text)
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

        // Ссылки на конфиги сущностей в полях с ModelKindAttribute; у самих сущностей их проверяет EntityModelChecks
        private static void ValidateModelKinds(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            foreach (var asset in assets)
            {
                if (asset == null || asset is EntityModel)
                    continue;

                foreach (var problem in ModelKindChecks.Check(asset))
                    errors.Add(Error(asset, problem));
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

        private static void ValidateLocationPictures(IReadOnlyList<ContentAsset> assets, List<ContentError> errors)
        {
            foreach (var location in assets.OfType<LocationModel>())
            {
                if (location.Type == LocationType.Expedition && location.Picture == null)
                    errors.Add(new ContentError(
                        ContentErrorKind.InvalidLocation,
                        GetPath(location),
                        "no picture for the expedition start screen",
                        location,
                        isWarning: true));
            }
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

        // Текст ошибки ссылки сам поле не называет
        private static ContentError Error(Object asset, ConfigProblem problem)
        {
            var message = problem.Kind == ContentErrorKind.WrongModelKind ? problem.ToString() : problem.Message;
            return new ContentError(problem.Kind, GetPath(asset), message, asset, problem.IsWarning);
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
