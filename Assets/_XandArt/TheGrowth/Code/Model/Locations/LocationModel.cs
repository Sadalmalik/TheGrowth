using System.Collections.Generic;
using TheGrowth.Core.Content;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Graphs;
using UnityEngine;

namespace TheGrowth.Model.Locations
{
    /// <summary>
    /// Конфиг локации: сцена, тип, поле (граф слотов) и колода экспедиции. Сцена грузится по имени (additive) и должна быть
    /// в Build Settings; на её корневом объекте - ровно один <c>LocationRoot</c> (Presentation). Имя сцены должно быть
    /// уникальным в проекте. Граф записывает редактор поля из компонента графа на сцене; совпадение проверяет валидатор
    /// контента. Колода раскладывается на поле при старте экспедиции (<see cref="DealSystem"/>). Пресеты
    /// (<see cref="ExpeditionPreset"/>) нужны только для Play из сцены экспедиции в редакторе.
    /// </summary>
    [CreateAssetMenu(menuName = "[Game]/Location", fileName = "Location")]
    public sealed class LocationModel : ContentAsset
    {
        [SerializeField]
        [Tooltip("Scene name without path and extension. The scene must be in Build Settings.")]
        private string m_SceneName;

        [SerializeField]
        private LocationType m_Type;

        [SerializeField]
        [Tooltip("Picture of the expedition on the expedition start screen.")]
        private Sprite m_Picture;

        [SerializeField]
        [Tooltip("Field graph of the scene. Written by the graph editor from the Graph component of the scene.")]
        private GraphModel m_Graph;

        [SerializeField]
        [Tooltip("Expedition deck: dealt on the field at the start of the expedition.")]
        private DeckModel m_Deck;

        [SerializeField]
        [Tooltip("Presets for Play from the expedition scene (Run as game), picked in the toolbar; the first is the default.")]
        private List<ExpeditionPreset> m_Presets = new List<ExpeditionPreset>();

        public string SceneName => m_SceneName;

        public LocationType Type => m_Type;

        // Картинка на экране старта экспедиции; null - не задана
        public Sprite Picture => m_Picture;

        // Поле локации; null - у локации нет поля
        public GraphModel Graph => m_Graph;

        // Колода экспедиции; null - колоды нет (раскладывается только герой)
        public DeckModel Deck => m_Deck;

        public IReadOnlyList<ExpeditionPreset> Presets => PresetList;

        // Только тесты
        internal List<ExpeditionPreset> PresetList => m_Presets ??= new List<ExpeditionPreset>();

        // Пресет по ID; ID не задан или такого пресета нет - первый; пресетов нет - null
        public ExpeditionPreset FindPreset(string id)
        {
            ExpeditionPreset first = null;
            foreach (var preset in PresetList)
            {
                if (preset == null)
                    continue;

                if (preset.Id == id)
                    return preset;

                if (first == null)
                    first = preset;
            }

            return first;
        }
    }
}
