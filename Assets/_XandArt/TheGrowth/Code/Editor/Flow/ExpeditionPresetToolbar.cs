using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;

namespace TheGrowth.EditorTools.Flow
{
    /// <summary>
    /// Список пресетов экспедиции рядом с "Run as game" (<see cref="RunAsGameToolbar"/>): пресеты локации открытой сцены, выбор -
    /// <see cref="ExpeditionPresetSelection"/>. Открытой локации экспедиции или пресетов нет - неактивен. Обновляется при смене
    /// открытых сцен и изменении локаций и пресетов.
    /// </summary>
    [InitializeOnLoad]
    public static class ExpeditionPresetToolbar
    {
        private const string ElementPath = "TheGrowth/Expedition preset";
        private const string NoPresets = "No presets";

        private const string Tooltip =
            "Expedition preset (hero and hand) for Play from the open expedition scene with Run as game.\n" +
            "The presets are listed in the location config.";

        static ExpeditionPresetToolbar()
        {
            EditorSceneManager.activeSceneChangedInEditMode += (_, _) => Refresh();
            EditorSceneManager.sceneOpened += (_, _) => Refresh();
            EditorSceneManager.sceneClosed += _ => Refresh();
            EditorApplication.projectChanged += Refresh;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            ObjectChangeEvents.changesPublished += HandleChangesPublished;
            EditorApplication.delayCall += Refresh;
        }

        [MainToolbarElement(ElementPath, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 1)]
        public static MainToolbarElement Create()
        {
            return Create(PlayModeStart.FindOpenLocation());
        }

        internal static MainToolbarElement Create(LocationModel location)
        {
            bool isExpedition = location != null && location.Type == LocationType.Expedition;
            var preset = isExpedition ? ExpeditionPresetSelection.Get(location) : null;
            var content = new MainToolbarContent(preset != null ? preset.name : NoPresets, Tooltip);
            return new MainToolbarDropdown(content, rect => ShowMenu(rect, location))
            {
                enabled = preset != null,
            };
        }

        private static void ShowMenu(Rect rect, LocationModel location)
        {
            var selected = ExpeditionPresetSelection.Get(location);
            var menu = new GenericMenu();
            foreach (var preset in location.Presets)
            {
                if (preset != null)
                    menu.AddItem(new GUIContent(preset.name), preset == selected, () => Select(location, preset));
            }

            menu.DropDown(rect);
        }

        private static void Select(LocationModel location, ExpeditionPreset preset)
        {
            ExpeditionPresetSelection.Set(location, preset);
            Refresh();
        }

        private static void Refresh()
        {
            MainToolbar.Refresh(ElementPath);
        }

        // Во время Play открыты другие сцены
        private static void HandlePlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
                Refresh();
        }

        // Правка списка в инспекторе: projectChanged придет только после сохранения ассета
        private static void HandleChangesPublished(ref ObjectChangeEventStream stream)
        {
            for (var i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties)
                    continue;

                stream.GetChangeAssetObjectPropertiesEvent(i, out ChangeAssetObjectPropertiesEventArgs change);
                var type = AssetDatabase.GetMainAssetTypeFromGUID(change.guid);
                if (type != typeof(LocationModel) && type != typeof(ExpeditionPreset))
                    continue;

                Refresh();
                return;
            }
        }
    }
}
