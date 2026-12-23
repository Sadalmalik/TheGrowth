using System;
using System.Linq;
using TheGrowth.Core.Content;
using TheGrowth.EditorTools.Content;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Heroes;
using TheGrowth.Model.Slots;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Expeditions
{
    /// <summary>
    /// Инспектор <see cref="ExpeditionPreset"/>: ID, герой и карты руки; под ID - что он занят другим пресетом, под героем и под
    /// каждой картой - причина, по которой она не попадёт в экспедицию (<see cref="HeroRules"/>,
    /// <see cref="ExpeditionPreset.CheckHand"/>).
    /// </summary>
    [CustomEditor(typeof(ExpeditionPreset))]
    public sealed class ExpeditionPresetEditor : UnityEditor.Editor
    {
        private const string RowClass = "expedition-preset-card";
        private const string ReasonClass = "expedition-preset-reason";

        private static readonly Color ReasonColor = new Color(0.94f, 0.77f, 0.3f);

        private SerializedProperty m_Hand;
        private Label m_IdReason;
        private Label m_HeroReason;
        private ListView m_List;
        private string[] m_Reasons = Array.Empty<string>();

        public override VisualElement CreateInspectorGUI()
        {
            m_Hand = serializedObject.FindProperty("m_Hand");
            m_IdReason = CreateReason();
            m_HeroReason = CreateReason();
            m_List = new ListView
            {
                showBoundCollectionSize = false,
                showAddRemoveFooter = true,
                showBorder = true,
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
                bindingPath = m_Hand.propertyPath,
                makeItem = CreateRow,
                bindItem = BindRow,
            };

            var root = new VisualElement();
            root.Add(new PropertyField(serializedObject.FindProperty("m_Id")));
            root.Add(m_IdReason);
            root.Add(new PropertyField(serializedObject.FindProperty("m_Hero")));
            root.Add(m_HeroReason);
            // Без сворачивания: причины видны сразу
            root.Add(new Label("Hand") { style = { marginLeft = 3f, marginTop = 6f, marginBottom = 2f } });
            root.Add(m_List);
            root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
            Refresh();
            return root;
        }

        private void Refresh()
        {
            var preset = (ExpeditionPreset)target;
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
            var assets = registry != null ? registry.Assets : Array.Empty<ContentAsset>();
            var capacity = SlotsConfig.GetHandCapacity(assets.OfType<SlotsConfig>());

            ExpeditionPresetChecks.IsIdFree(preset, assets, out string idReason);
            ShowReason(m_IdReason, idReason);
            HeroRules.CanBeHero(preset.Hero, out string heroReason);
            ShowReason(m_HeroReason, heroReason);
            m_Reasons = preset.CheckHand(capacity);
            m_List.Query(className: RowClass).ForEach(ShowRowReason);
        }

        private static VisualElement CreateRow()
        {
            var row = new VisualElement();
            row.AddToClassList(RowClass);
            row.Add(new PropertyField { label = string.Empty });
            row.Add(CreateReason());
            return row;
        }

        // Список перерисовывается позже изменения массива: строки за его концом пропускаются
        private void BindRow(VisualElement row, int index)
        {
            row.userData = index;
            if (index < m_Hand.arraySize)
                row.Q<PropertyField>().BindProperty(m_Hand.GetArrayElementAtIndex(index));

            ShowRowReason(row);
        }

        private void ShowRowReason(VisualElement row)
        {
            var reason = row.userData is int index && index < m_Reasons.Length ? m_Reasons[index] : null;
            ShowReason(row.Q<Label>(className: ReasonClass), reason);
        }

        private static Label CreateReason()
        {
            var label = new Label();
            label.AddToClassList(ReasonClass);
            label.style.color = ReasonColor;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginLeft = 3f;
            label.style.marginBottom = 2f;
            return label;
        }

        private static void ShowReason(Label label, string reason)
        {
            label.text = reason;
            label.style.display = reason != null ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
