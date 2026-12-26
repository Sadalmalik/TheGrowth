using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Animations
{
    /// <summary>
    /// Инспектор <see cref="AnimationProfile"/>: разделы боксами, тип операции - в заголовке раздела, видны только поля,
    /// которые при нем действуют (<see cref="AnimationProfileTable"/>). Скрытые значения не меняются.
    /// </summary>
    [CustomEditor(typeof(AnimationProfile))]
    [CanEditMultipleObjects]
    public sealed class AnimationProfileEditor : UnityEditor.Editor
    {
        private const string StylePath =
            ContentRegistryBuilder.ContentRoot + "/Code/Editor/Animations/AnimationProfileEditor.uss";
        private const string RootClass = "animation-profile";

        private static readonly ProfileChoice[] PivotOrigins = { new(1, "Start"), new(0, "End") };

        private static readonly ProfileChoice[] PivotScales =
        {
            new((int)PositionCurveScaleType.None, "None"),
            new((int)PositionCurveScaleType.Distance, "Distance"),
            new((int)PositionCurveScaleType.AxisX, "Axis X"),
            new((int)PositionCurveScaleType.AxisY, "Axis Y"),
            new((int)PositionCurveScaleType.AxisBoth, "Axis Both"),
        };

        private SerializedProperty m_PivotSpace;

        private AnimationProfileSection m_Scale;
        private AnimationProfileSection m_Position;
        private AnimationProfileSection m_Color;
        private AnimationProfileSection m_Rotation;

        private AnimationProfileRowView m_Pivot1;
        private AnimationProfileRowView m_Pivot2;
        private ProfileChoiceField m_PivotOrigin;
        private ProfileChoiceField m_PivotScale;

        private void OnEnable()
        {
            Undo.undoRedoPerformed += HandleUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= HandleUndoRedo;
        }

        private void HandleUndoRedo()
        {
            if (m_PivotSpace == null)
                return;

            serializedObject.Update();
            Refresh();
        }

        public override VisualElement CreateInspectorGUI()
        {
            m_PivotSpace = Find(nameof(AnimationProfile.pivotSpace));
            m_Scale = CreateScale();
            m_Position = CreatePosition();
            m_Color = CreateColor();
            m_Rotation = CreateRotation();

            var root = new VisualElement();
            root.AddToClassList(RootClass);
            EditorControlTool.AddStyles(root);
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            root.Add(CreateMain());
            root.Add(m_Scale);
            root.Add(m_Position);
            root.Add(m_Color);
            root.Add(m_Rotation);
            Refresh();

            // Отслеживание видит изменения только первого из выделенных профилей; остальные - по событиям полей и Undo
            root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
            root.RegisterCallback<ChangeEvent<string>>(HandlePopupChanged);
            return root;
        }

        private void HandlePopupChanged(ChangeEvent<string> evt)
        {
            if (evt.target is PopupField<string>)
                Refresh();
        }

        private AnimationProfileSection CreateMain()
        {
            var time = AnimationProfileRowView.Create(Find(nameof(AnimationProfile.time)));
            time.AddToClassList("animation-profile__time");
            time.Add(new Label("s"));
            time.Show("Time");
            return new AnimationProfileSection("Main", time);
        }

        private AnimationProfileSection CreateScale()
        {
            return new AnimationProfileSection(
                "Scale",
                Find(nameof(AnimationProfile.scaleType)),
                type => AnimationProfileTable.GetScaleRows((ScaleCurveType)type),
                CreateRow(nameof(AnimationProfile.scaleCurveX)),
                CreateRow(nameof(AnimationProfile.scaleCurveY)),
                CreateRow(nameof(AnimationProfile.scaleCurveZ)));
        }

        private AnimationProfileSection CreatePosition()
        {
            var origin = Find(nameof(AnimationProfile.pivotRelativeToStart));
            var scale = Find(nameof(AnimationProfile.positionScaleType));
            m_Pivot1 = CreateVectorRow(nameof(AnimationProfile.bezierPivot1));
            m_Pivot2 = CreateVectorRow(nameof(AnimationProfile.bezierPivot2));
            m_PivotOrigin = new ProfileChoiceField(origin, PivotOrigins);
            m_PivotScale = new ProfileChoiceField(
                scale,
                PivotScales,
                value => AnimationProfileTable.HasEffect((PositionCurveScaleType)value, GetPivotSpace()));

            return new AnimationProfileSection(
                "Position",
                Find(nameof(AnimationProfile.positionType)),
                type => AnimationProfileTable.GetPositionRows((PositionCurveType)type, GetPivotSpace()),
                CreateVectorRow(nameof(AnimationProfile.positionShift)),
                m_Pivot1,
                AnimationProfileRowView.Create(origin, m_PivotOrigin),
                m_Pivot2,
                CreateRow(nameof(AnimationProfile.pivotSpace)),
                AnimationProfileRowView.Create(scale, m_PivotScale),
                CreateRow(nameof(AnimationProfile.positionMirrorType)),
                CreateRow(nameof(AnimationProfile.positionAspectType)),
                CreateRow(nameof(AnimationProfile.positionCurve)));
        }

        private AnimationProfileSection CreateColor()
        {
            return new AnimationProfileSection(
                "Color",
                Find(nameof(AnimationProfile.colorType)),
                type => AnimationProfileTable.GetColorRows((ColorCurveType)type),
                AnimationProfileRowView.CreateColors(
                    Find(nameof(AnimationProfile.startColor)),
                    Find(nameof(AnimationProfile.endColor))),
                CreateRow(nameof(AnimationProfile.gradient)),
                CreateRow(nameof(AnimationProfile.colorCurve)));
        }

        private AnimationProfileSection CreateRotation()
        {
            return new AnimationProfileSection(
                "Rotation",
                Find(nameof(AnimationProfile.rotationType)),
                type => AnimationProfileTable.GetRotationRows((RotationCurveType)type),
                AnimationProfileRowView.CreateRange(
                    Find(nameof(AnimationProfile.startAngle)),
                    Find(nameof(AnimationProfile.endAngle))),
                CreateVectorRow(nameof(AnimationProfile.startAngleFull)),
                CreateVectorRow(nameof(AnimationProfile.endAngleFull)),
                CreateRow(nameof(AnimationProfile.rotationRelative)),
                CreateRow(nameof(AnimationProfile.angleCurve)));
        }

        private AnimationProfileRowView CreateRow(string field)
        {
            return AnimationProfileRowView.Create(Find(field));
        }

        private AnimationProfileRowView CreateVectorRow(string field)
        {
            return AnimationProfileRowView.CreateVector(Find(field));
        }

        private SerializedProperty Find(string field)
        {
            return serializedObject.FindProperty(field);
        }

        private PositionCurveSpace? GetPivotSpace()
        {
            if (m_PivotSpace.hasMultipleDifferentValues)
                return null;

            return (PositionCurveSpace)m_PivotSpace.intValue;
        }

        private void Refresh()
        {
            serializedObject.SetIsDifferentCacheDirty();
            m_Scale.Refresh();
            m_Position.Refresh();
            m_Color.Refresh();
            m_Rotation.Refresh();

            var axes = AnimationProfileTable.GetPivotAxes(GetPivotSpace());
            m_Pivot1.SetNumberLabels(axes);
            m_Pivot2.SetNumberLabels(axes);
            m_PivotOrigin.Refresh();
            m_PivotScale.Refresh();
        }
    }
}
