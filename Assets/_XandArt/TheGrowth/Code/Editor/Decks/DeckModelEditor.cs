using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Locations;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Decks
{
    /// <summary>
    /// Инспектор <see cref="DeckModel"/>: ID, карта-заполнитель, таблица строк с ошибками <see cref="DeckChecks.CheckDeck"/> у
    /// своих полей и итогом, локации с этой колодой (<see cref="DeckLocationList"/>). Изменения - с Undo.
    /// </summary>
    [CustomEditor(typeof(DeckModel))]
    [CanEditMultipleObjects]
    public sealed class DeckModelEditor : UnityEditor.Editor
    {
        private const string StylePath = ContentRegistryBuilder.ContentRoot + "/Code/Editor/Decks/DeckModelEditor.uss";
        private const string ModelProperty = "m_Model";
        private const string CountProperty = "m_Count";
        private const string KeepInDeckProperty = "m_KeepInDeck";
        private const float CountWidth = 60f;
        private const float KeepInDeckWidth = 84f;

        private readonly ModelKindAttribute m_CardKind = new ModelKindAttribute(EntityKind.Card);
        private Label m_Totals;
        private List<DeckRowError> m_RowErrors = new List<DeckRowError>();
        private PropertyTable m_Table;
        private DeckLocationList m_Locations;

        private DeckModel Deck => (DeckModel)target;

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorControlTool.AddStyles(root);
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            root.Add(new PropertyField(serializedObject.FindProperty("m_Id")));
            root.Add(CreateFiller());
            m_Table = CreateTable();
            root.Add(m_Table);
            if (serializedObject.isEditingMultipleObjects)
                return root;

            m_Totals = new Label();
            m_Table.Footer.Add(m_Totals);
            m_Locations = new DeckLocationList(Deck, ContentCatalogTool.LoadAssets<LocationModel>);
            root.Add(m_Locations);
            m_Table.ErrorsUpdating = UpdateDeck;
            return root;
        }

        private VisualElement CreateFiller()
        {
            var filler = serializedObject.FindProperty("m_FillerCard");
            return new ModelField(filler, m_CardKind, filler.displayName) { GetNote = GetCardNote, CanClear = true };
        }

        private PropertyTable CreateTable()
        {
            var table = new PropertyTable(
                serializedObject.FindProperty("m_Entries"),
                "Entries",
                new PropertyTableColumn("Card", 0f, CreateCard)
                {
                    GetError = (_, row) => GetRowError(row, DeckRowField.Model),
                },
                new PropertyTableColumn("Count", CountWidth, row => CreateField(row, CountProperty))
                {
                    ClassName = "growth-deck__count",
                    GetError = (_, row) => GetRowError(row, DeckRowField.Count),
                },
                new PropertyTableColumn("Keep in deck", KeepInDeckWidth, row => CreateField(row, KeepInDeckProperty))
                {
                    ClassName = "growth-deck__keep",
                })
            {
                AddRequested = OpenPicker,
            };
            table.AddButton.tooltip = "Add card";
            return table;
        }

        private VisualElement CreateCard(SerializedProperty row)
        {
            return new ModelField(row.FindPropertyRelative(ModelProperty), m_CardKind) { GetNote = GetCardNote };
        }

        private static VisualElement CreateField(SerializedProperty row, string property)
        {
            return new PropertyField(row.FindPropertyRelative(property), string.Empty);
        }

        private void OpenPicker(VisualElement anchor)
        {
            var items = ModelPicker.CreateItems(m_CardKind, getNote: GetCardNote);
            ModelPicker.Open(anchor, m_CardKind, items, AddCard);
        }

        internal void AddCard(EntityModel model)
        {
            m_Table.AppendRow(row => row.FindPropertyRelative(ModelProperty).objectReferenceValue = model);
        }

        // Сколько этой карты уже в колоде; у нескольких колод числа разные
        private string GetCardNote(EntityModel model)
        {
            return serializedObject.isEditingMultipleObjects ? null : DeckSummaryTool.DescribeCount(Deck, model);
        }

        private void UpdateDeck()
        {
            m_RowErrors = DeckChecks.CheckDeck(Deck);
            var onField = DeckSummaryTool.CountCards(Deck, keepInDeck: false);
            var inDeck = DeckSummaryTool.CountCards(Deck, keepInDeck: true);
            m_Totals.text = $"On field <b>{onField}</b> <color=#A8A8A8>· In deck {inDeck}</color>";
            m_Locations.Refresh();
        }

        private string GetRowError(int row, DeckRowField field)
        {
            foreach (var error in m_RowErrors)
            {
                if (error.Row == row && error.Field == field)
                    return error.Message;
            }

            return null;
        }
    }
}
