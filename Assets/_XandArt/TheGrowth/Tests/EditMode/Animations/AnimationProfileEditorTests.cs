using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.EditorTools.Animations;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Animations
{
    /// <summary>
    /// Инспектор профиля (<see cref="AnimationProfileEditor"/>) в окне: видимые строки по типам, скрытые значения целы,
    /// время не меньше нуля, подписи осей и масштаб опорных точек, несколько выделенных профилей, Undo.
    /// </summary>
    public sealed class AnimationProfileEditorTests
    {
        private const double Timeout = 5.0;

        // Отслеживание изменений включается не сразу: правка поля в первые кадры окна не замечается
        private const double BindingDelay = 0.3;

        private readonly List<Object> m_Objects = new();
        private EditorWindow m_Window;
        private VisualElement m_Root;

        [TearDown]
        public void TearDown()
        {
            if (m_Window != null)
                m_Window.Close();

            foreach (var item in m_Objects)
                Object.DestroyImmediate(item);

            m_Objects.Clear();
        }

        private AnimationProfile CreateProfile()
        {
            var profile = ScriptableObject.CreateInstance<AnimationProfile>();
            m_Objects.Add(profile);
            return profile;
        }

        private IEnumerator Open(params AnimationProfile[] profiles)
        {
            var editor = Editor.CreateEditor(profiles);
            m_Objects.Insert(0, editor);
            m_Window = ScriptableObject.CreateInstance<InspectorWindow>();
            m_Window.ShowPopup();
            m_Root = new InspectorElement(editor);
            m_Window.rootVisualElement.Add(m_Root);
            var end = EditorApplication.timeSinceStartup + BindingDelay;
            while (EditorApplication.timeSinceStartup < end)
                yield return null;
        }

        private IEnumerator WaitFor(Func<bool> condition, string message)
        {
            var end = EditorApplication.timeSinceStartup + Timeout;
            while (!condition() && EditorApplication.timeSinceStartup < end)
                yield return null;

            Assert.IsTrue(condition(), message);
        }

        private AnimationProfileSection GetSection(string name)
        {
            return m_Root.Q<AnimationProfileSection>(name);
        }

        private string[] GetLabels(string section)
        {
            return GetSection(section).VisibleRows.Select(row => row.Text).ToArray();
        }

        private static string[] GetLabels(IEnumerable<AnimationProfileRow> rows)
        {
            return rows.Select(row => row.Label).ToArray();
        }

        private AnimationProfileRowView GetRow(string section, string field)
        {
            return GetSection(section).VisibleRows.Single(row => row.Field == field);
        }

        private static void BeginAction()
        {
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
        }

        [Test]
        public void Rows_FollowTypes()
        {
            var profile = CreateProfile();
            foreach (ScaleCurveType type in Enum.GetValues(typeof(ScaleCurveType)))
            {
                profile.scaleType = type;
                AssertRows(profile, "Scale", AnimationProfileTable.GetScaleRows(type));
            }

            foreach (PositionCurveSpace space in Enum.GetValues(typeof(PositionCurveSpace)))
            foreach (PositionCurveType type in Enum.GetValues(typeof(PositionCurveType)))
            {
                profile.pivotSpace = space;
                profile.positionType = type;
                AssertRows(profile, "Position", AnimationProfileTable.GetPositionRows(type, space));
            }

            foreach (ColorCurveType type in Enum.GetValues(typeof(ColorCurveType)))
            {
                profile.colorType = type;
                AssertRows(profile, "Color", AnimationProfileTable.GetColorRows(type));
            }

            foreach (RotationCurveType type in Enum.GetValues(typeof(RotationCurveType)))
            {
                profile.rotationType = type;
                AssertRows(profile, "Rotation", AnimationProfileTable.GetRotationRows(type));
            }
        }

        // Без окна: строки расставляются при создании инспектора
        private void AssertRows(AnimationProfile profile, string section, IReadOnlyList<AnimationProfileRow> rows)
        {
            var editor = Editor.CreateEditor(profile);
            m_Root = editor.CreateInspectorGUI();

            Assert.AreEqual(GetLabels(rows), GetLabels(section));
            Assert.AreEqual(rows.Count > 0, GetSection(section).IsBodyVisible);
            Assert.AreEqual(rows.Count == 0, GetSection(section).ClassListContains("growth-section--collapsed"));
            Object.DestroyImmediate(editor);
        }

        [UnityTest]
        public IEnumerator TypeChange_HidesRows_KeepsValues_Undo()
        {
            var profile = CreateProfile();
            profile.positionType = PositionCurveType.Static;
            profile.positionShift = new Vector3(1f, 2f, 3f);
            yield return Open(profile);
            var section = GetSection("Position");
            var type = section.Q<PopupField<string>>();
            Assert.AreEqual((int)PositionCurveType.Static, type.index);

            BeginAction();
            type.value = type.choices[(int)PositionCurveType.None];
            yield return WaitFor(() => !section.IsBodyVisible, "Body is still visible");
            Assert.AreEqual(PositionCurveType.None, profile.positionType);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), profile.positionShift);

            Undo.PerformUndo();
            yield return WaitFor(() => section.IsBodyVisible, "Body is hidden after Undo");
            Assert.AreEqual(PositionCurveType.Static, profile.positionType);
            Assert.AreEqual(new[] { "Shift", "Curve" }, GetLabels("Position"));
        }

        [UnityTest]
        public IEnumerator Time_IsNumber_NotNegative()
        {
            var profile = CreateProfile();
            profile.time = 0.35f;
            yield return Open(profile);
            var field = GetSection("Main").Q<FloatField>();
            Assert.AreEqual(0.35f, field.value);
            Assert.IsNull(GetSection("Main").Q<Slider>());

            field.value = -2f;
            yield return WaitFor(() => profile.time == 0f, "Time is not clamped");
            yield return WaitFor(() => field.value == 0f, "Time field shows a negative value");

            field.value = 12.5f;
            yield return WaitFor(() => profile.time == 12.5f, "Time is not written");
        }

        [UnityTest]
        public IEnumerator PivotSpace_ChangesAxesAndScale()
        {
            var profile = CreateProfile();
            profile.positionType = PositionCurveType.Cubic;
            profile.positionScaleType = PositionCurveScaleType.AxisX;
            yield return Open(profile);
            Assert.AreEqual(new[] { "X", "Y", "Z" }, GetAxes(nameof(AnimationProfile.bezierPivot1)));
            var scale = GetSection("Position").Query<ProfileChoiceField>().Last();
            Assert.AreEqual("Axis X", scale.Text);
            Assert.IsTrue(scale.CanPick((int)PositionCurveScaleType.AxisY));

            profile.pivotSpace = PositionCurveSpace.Movement;
            yield return WaitFor(() => scale.Text == "Axis X — no effect", "Pivot scale is not marked");

            Assert.AreEqual(new[] { "Side", "Up", "Fwd" }, GetAxes(nameof(AnimationProfile.bezierPivot1)));
            Assert.AreEqual(new[] { "Side", "Up", "Fwd" }, GetAxes(nameof(AnimationProfile.bezierPivot2)));
            Assert.AreEqual(PositionCurveScaleType.AxisX, profile.positionScaleType);
            Assert.IsFalse(scale.CanPick((int)PositionCurveScaleType.AxisY));
            Assert.IsTrue(scale.CanPick((int)PositionCurveScaleType.Distance));
        }

        private string[] GetAxes(string field)
        {
            return GetRow("Position", field).Numbers.Select(number => number.label).ToArray();
        }

        [UnityTest]
        public IEnumerator Choice_WritesAllProfiles_Undo()
        {
            var first = CreateProfile();
            var second = CreateProfile();
            first.positionType = second.positionType = PositionCurveType.Quadratic;
            second.pivotRelativeToStart = true;
            yield return Open(first, second);
            var origin = GetSection("Position").Query<ProfileChoiceField>().First();
            Assert.IsTrue(origin.showMixedValue);

            BeginAction();
            origin.Pick(0);
            Assert.IsFalse(second.pivotRelativeToStart);
            Assert.AreEqual("End", origin.Text);
            Assert.AreEqual("Change Animation Profile", Undo.GetCurrentGroupName());
            Assert.IsFalse(origin.showMixedValue);

            Undo.PerformUndo();
            yield return WaitFor(() => origin.showMixedValue, "Choice does not follow Undo");
            Assert.IsFalse(first.pivotRelativeToStart);
            Assert.IsTrue(second.pivotRelativeToStart);
        }

        [UnityTest]
        public IEnumerator SeveralProfiles_AxisEdit_KeepsOtherAxes()
        {
            var first = CreateProfile();
            var second = CreateProfile();
            first.positionType = second.positionType = PositionCurveType.Static;
            first.positionShift = new Vector3(1f, 2f, 3f);
            second.positionShift = new Vector3(4f, 5f, 6f);
            yield return Open(first, second);
            var x = GetRow("Position", nameof(AnimationProfile.positionShift)).Numbers[0];
            Assert.IsTrue(x.showMixedValue);

            x.value = 7f;
            yield return WaitFor(() => second.positionShift.x == 7f, "Axis is not written");
            Assert.AreEqual(new Vector3(7f, 2f, 3f), first.positionShift);
            Assert.AreEqual(new Vector3(7f, 5f, 6f), second.positionShift);
        }

        [UnityTest]
        public IEnumerator SeveralProfiles_DifferentTypes_ShowOnlyType()
        {
            var first = CreateProfile();
            var second = CreateProfile();
            first.scaleType = ScaleCurveType.Uniform;
            second.scaleType = ScaleCurveType.Separate;
            first.colorType = second.colorType = ColorCurveType.Gradient;
            yield return Open(first, second);
            Assert.IsFalse(GetSection("Scale").IsBodyVisible);
            Assert.AreEqual(new[] { "Gradient", "Curve" }, GetLabels("Color"));

            BeginAction();
            var type = GetSection("Scale").Q<PopupField<string>>();
            type.value = type.choices[(int)ScaleCurveType.Uniform];
            yield return WaitFor(() => GetSection("Scale").IsBodyVisible, "Rows of the common type are hidden");
            Assert.AreEqual(ScaleCurveType.Uniform, second.scaleType);
            Assert.AreEqual(new[] { "Curve" }, GetLabels("Scale"));

            Undo.PerformUndo();
            yield return WaitFor(() => !GetSection("Scale").IsBodyVisible, "Rows are visible after Undo");
            Assert.AreEqual(ScaleCurveType.Separate, second.scaleType);
            yield return WaitFor(() => type.showMixedValue, "Type popup does not follow Undo");
        }

        private sealed class InspectorWindow : EditorWindow
        {
        }
    }
}
