using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Expeditions;
using TheGrowth.EditorTools.SceneObjects;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Expeditions;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.Slots;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheGrowth.EditorTools.Locations
{
    /// <summary>
    /// Проверки сцены локации для валидатора контента, за одно открытие: области (<see cref="CameraAreaChecks"/>), вьюхи
    /// объектов (<see cref="SceneObjectViewChecks"/>), экран старта экспедиции (<see cref="ExpeditionStartChecks"/>) и имена,
    /// которые сверяются с контентом. Сцена читается с диска, открытые не меняются: их несохранённые правки не видны.
    /// </summary>
    public static class LocationSceneChecks
    {
        // Сцены нет - null. defaultCameras - камеры областей без своей, по типам локаций с этой сценой; могут быть null
        public static LocationSceneReport CheckScene(string sceneName, params LocationCamera[] defaultCameras)
        {
            var path = FindScene(sceneName);
            if (path == null)
                return null;

            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var roots = scene.GetRootGameObjects();
                var areas = LocationRoot.TryFind(roots, out LocationRoot root, out _)
                    ? root.GetComponentsInChildren<CameraArea>(includeInactive: true)
                    : new CameraArea[0];
                var views = FindAll<SceneObjectView>(roots);
                var decks = FindAll<LocationDeckView>(roots);
                var locationPlaces = FindAll<LocationPlace>(roots);
                var startErrors = ExpeditionStartChecks.Check(
                    locationPlaces,
                    decks,
                    FindAll<LoadoutFilter>(roots),
                    FindAll<ExpeditionStartButton>(roots));
                var exits = areas.Where(area => area.Exit != null).Select(area => area.Exit);
                return new LocationSceneReport(
                    path,
                    areas.Select(area => area.Id).Where(id => !string.IsNullOrEmpty(id)).ToList(),
                    views.Where(view => view.Model != null).Select(view => (view.Model, view.Place)).ToList(),
                    views.Where(view => view.Model != null && !SceneObjectViewChecks.HasCollider(view))
                        .Select(view => (view.Model, view.name))
                        .ToList(),
                    defaultCameras.SelectMany(camera => CameraAreaChecks.Check(areas, camera)).Distinct().ToList(),
                    SceneObjectViewChecks.Check(views).Concat(startErrors).ToList(),
                    decks.Select(deck => (deck.Tag, deck.name)).ToList(),
                    locationPlaces.Where(place => place.Location != null).Select(place => place.Location).ToList(),
                    exits.Where(exit => exit.Model != null).Select(exit => (exit.Model, exit.name)).ToList());
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static List<T> FindAll<T>(IEnumerable<GameObject> roots)
        {
            return roots.SelectMany(root => root.GetComponentsInChildren<T>(includeInactive: true)).ToList();
        }

        private static string FindScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return null;

            return AssetDatabase.FindAssets($"t:{nameof(SceneAsset)} {sceneName}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(path => Path.GetFileNameWithoutExtension(path) == sceneName);
        }
    }

    // Одна сцена локации: имена для скриптов и ошибки
    public sealed class LocationSceneReport
    {
        public string ScenePath { get; }

        public IReadOnlyList<string> Areas { get; }

        // Места вьюх объектов сцены; без имени - пусто
        public IReadOnlyList<(EntityModel Model, string Place)> Places { get; }

        // Вьюхи без коллайдера: кликнуть по ним нельзя
        public IReadOnlyList<(EntityModel Model, string Name)> NotClickable { get; }

        public IReadOnlyList<string> AreaErrors { get; }

        public IReadOnlyList<string> ObjectErrors { get; }

        // Теги столбцов карт колоды; не задан - пусто
        public IReadOnlyList<(string Tag, string Name)> DeckTags { get; }

        // Локации, у которых есть место на экране старта экспедиции
        public IReadOnlyList<LocationModel> StartLocations { get; }

        // Выходы областей (CameraArea.Exit)
        public IReadOnlyList<(EntityModel Model, string Name)> Exits { get; }

        public LocationSceneReport(
            string scenePath,
            IReadOnlyList<string> areas,
            IReadOnlyList<(EntityModel Model, string Place)> places,
            IReadOnlyList<(EntityModel Model, string Name)> notClickable,
            IReadOnlyList<string> areaErrors,
            IReadOnlyList<string> objectErrors,
            IReadOnlyList<(string Tag, string Name)> deckTags,
            IReadOnlyList<LocationModel> startLocations,
            IReadOnlyList<(EntityModel Model, string Name)> exits)
        {
            ScenePath = scenePath;
            Areas = areas;
            Places = places;
            NotClickable = notClickable;
            AreaErrors = areaErrors;
            ObjectErrors = objectErrors;
            DeckTags = deckTags;
            StartLocations = startLocations;
            Exits = exits;
        }
    }
}
