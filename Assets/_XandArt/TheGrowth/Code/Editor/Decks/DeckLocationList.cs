using System;
using System.Collections.Generic;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Locations;
using UnityEditor;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Decks
{
    /// <summary>
    /// Локации с колодой: клетки под карты и что выйдет при раскладке (<see cref="DeckSummaryTool.Describe"/>); клик по строке
    /// выбирает локацию. За локациями и графами следит сам, об изменении колоды сообщает инспектор (<see cref="Refresh"/>).
    /// </summary>
    public sealed class DeckLocationList : VisualElement
    {
        private readonly DeckModel m_Deck;
        private readonly Func<IReadOnlyList<LocationModel>> m_FindLocations;
        private readonly VisualElement m_Rows = new VisualElement();
        private IReadOnlyList<LocationModel> m_Locations = Array.Empty<LocationModel>();

        /// <param name="findLocations">Все локации; вызывается при показе и при изменении ассетов проекта.</param>
        public DeckLocationList(DeckModel deck, Func<IReadOnlyList<LocationModel>> findLocations)
        {
            m_Deck = deck;
            m_FindLocations = findLocations;
            EditorControlTool.AddStyles(this);
            AddToClassList("growth-table__frame");
            AddToClassList("growth-deck-locations");
            var title = new Label("Used by locations");
            title.AddToClassList("growth-table__title");
            Add(title);
            Add(m_Rows);

            RegisterCallback<AttachToPanelEvent>(HandleAttach);
            RegisterCallback<DetachFromPanelEvent>(HandleDetach);
        }

        private void HandleAttach(AttachToPanelEvent evt)
        {
            // Пока вкладку не было видно, правки не отслеживались
            Reload();
            EditorApplication.projectChanged += Reload;
            ObjectChangeEvents.changesPublished += HandleChanges;
        }

        private void HandleDetach(DetachFromPanelEvent evt)
        {
            EditorApplication.projectChanged -= Reload;
            ObjectChangeEvents.changesPublished -= HandleChanges;
        }

        public void Refresh()
        {
            // Ассет колоды удалили, а инспектор еще открыт
            if (m_Deck == null)
                return;

            m_Rows.Clear();
            foreach (var location in m_Locations)
            {
                if (location == null || location.Deck != m_Deck)
                    continue;

                var info = DeckSummaryTool.Describe(location);
                m_Rows.Add(CreateRow(info));
            }

            if (m_Rows.childCount > 0)
                return;

            var empty = new Label("Not used by any location");
            empty.AddToClassList("growth-table__empty");
            m_Rows.Add(empty);
        }

        private void Reload()
        {
            m_Locations = m_FindLocations();
            Refresh();
        }

        // Объект ищем по ID: у графа в памяти нет GUID
        private void HandleChanges(ref ObjectChangeEventStream stream)
        {
            for (var i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties)
                    continue;

                stream.GetChangeAssetObjectPropertiesEvent(i, out ChangeAssetObjectPropertiesEventArgs change);
                if (EditorUtility.InstanceIDToObject(change.instanceId) is not (LocationModel or GraphModel))
                    continue;

                Refresh();
                return;
            }
        }

        private static VisualElement CreateRow(DeckLocationInfo info)
        {
            var row = new VisualElement { tooltip = info.Details };
            row.AddToClassList("growth-table__line");
            row.AddToClassList("growth-deck-location");
            var locationName = ContentCatalogTool.GetName(info.Location);
            row.Add(CreateText(locationName, "growth-deck-location__name"));
            row.Add(CreateText(info.Cells, "growth-deck-location__cells"));
            var result = CreateText(info.Result, "growth-deck-location__result");
            result.AddToClassList(GetResultClass(info.State));
            row.Add(result);
            row.RegisterCallback<ClickEvent>(_ => Select(info.Location));
            return row;
        }

        private static void Select(LocationModel location)
        {
            Selection.activeObject = location;
            EditorGUIUtility.PingObject(location);
        }

        private static string GetResultClass(DeckLocationState state)
        {
            return state switch
            {
                DeckLocationState.NoGraph => "growth-text--error",
                DeckLocationState.NoPlayerSpawn => "growth-text--error",
                DeckLocationState.EmptyCells => "growth-text--warning",
                DeckLocationState.CardsLeft => "growth-text--warning",
                DeckLocationState.Full => "growth-text--good",
                _ => "growth-text--dim",
            };
        }

        private static Label CreateText(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }
    }
}
