using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.EditorTools.Animations;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Animations
{
    /// <summary>
    /// Таблица полей профиля по типам операций (<see cref="AnimationProfileTable"/>): строки, подписи и порядок; действие
    /// масштаба опорных точек; совпадение с расчетом пути; ни одно поле профиля не потеряно.
    /// </summary>
    public sealed class AnimationProfileTableTests
    {
        private const string PivotRows = "Pivot space: pivotSpace; Pivot scale: positionScaleType";
        private const string WorldRows = "Mirror: positionMirrorType; Aspect: positionAspectType";
        private const string QuadraticRows = "Pivot: bezierPivot1; Pivot from: pivotRelativeToStart; " + PivotRows;
        private const string CubicRows = "Pivot 1: bezierPivot1; Pivot 2: bezierPivot2; " + PivotRows;
        private const string PositionCurve = "Curve: positionCurve";
        private const string AngleRows = "Angle: startAngle, endAngle; Relative: rotationRelative; Curve: angleCurve";

        private static void AssertRows(string expected, IEnumerable<AnimationProfileRow> rows)
        {
            var texts = rows.Select(row => $"{row.Label}: {string.Join(", ", row.Fields)}");
            Assert.AreEqual(expected, string.Join("; ", texts));
        }

        [TestCase(ScaleCurveType.None, "")]
        [TestCase(ScaleCurveType.Uniform, "Curve: scaleCurveX")]
        [TestCase(ScaleCurveType.Separate, "Curve X: scaleCurveX; Curve Y: scaleCurveY; Curve Z: scaleCurveZ")]
        public void Scale(ScaleCurveType type, string expected)
        {
            AssertRows(expected, AnimationProfileTable.GetScaleRows(type));
        }

        [TestCase(PositionCurveType.None, PositionCurveSpace.World, "")]
        [TestCase(PositionCurveType.None, PositionCurveSpace.Movement, "")]
        [TestCase(PositionCurveType.Static, PositionCurveSpace.World, "Shift: positionShift; " + PositionCurve)]
        [TestCase(PositionCurveType.Static, PositionCurveSpace.Movement, "Shift: positionShift; " + PositionCurve)]
        [TestCase(PositionCurveType.Linear, PositionCurveSpace.World, PositionCurve)]
        [TestCase(PositionCurveType.Linear, PositionCurveSpace.Movement, PositionCurve)]
        [TestCase(PositionCurveType.Quadratic, PositionCurveSpace.World, QuadraticRows + "; " + WorldRows + "; " + PositionCurve)]
        [TestCase(PositionCurveType.Quadratic, PositionCurveSpace.Movement, QuadraticRows + "; " + PositionCurve)]
        [TestCase(PositionCurveType.Cubic, PositionCurveSpace.World, CubicRows + "; " + WorldRows + "; " + PositionCurve)]
        [TestCase(PositionCurveType.Cubic, PositionCurveSpace.Movement, CubicRows + "; " + PositionCurve)]
        public void Position(PositionCurveType type, PositionCurveSpace space, string expected)
        {
            AssertRows(expected, AnimationProfileTable.GetPositionRows(type, space));
        }

        [Test]
        public void Position_DifferentSpaces_NoWorldRows()
        {
            var rows = AnimationProfileTable.GetPositionRows(PositionCurveType.Cubic, null);

            AssertRows(CubicRows + "; " + PositionCurve, rows);
        }

        [TestCase(ColorCurveType.None, "")]
        [TestCase(ColorCurveType.Colors, "Start → End: startColor, endColor; Curve: colorCurve")]
        [TestCase(ColorCurveType.Gradient, "Gradient: gradient; Curve: colorCurve")]
        public void Color(ColorCurveType type, string expected)
        {
            AssertRows(expected, AnimationProfileTable.GetColorRows(type));
        }

        [TestCase(RotationCurveType.None, "")]
        [TestCase(RotationCurveType.RotateX, AngleRows)]
        [TestCase(RotationCurveType.RotateY, AngleRows)]
        [TestCase(RotationCurveType.RotateZ, AngleRows)]
        [TestCase(
            RotationCurveType.RotateWorld,
            "From: startAngleFull; To: endAngleFull; Relative: rotationRelative; Curve: angleCurve")]
        [TestCase(RotationCurveType.ToTarget, "Curve: angleCurve")]
        public void Rotation(RotationCurveType type, string expected)
        {
            AssertRows(expected, AnimationProfileTable.GetRotationRows(type));
        }

        [TestCase(PositionCurveScaleType.None, true)]
        [TestCase(PositionCurveScaleType.Distance, true)]
        [TestCase(PositionCurveScaleType.AxisX, false)]
        [TestCase(PositionCurveScaleType.AxisY, false)]
        [TestCase(PositionCurveScaleType.AxisBoth, false)]
        public void PivotScale_AxesActOnlyInWorld(PositionCurveScaleType scale, bool inMovement)
        {
            Assert.IsTrue(AnimationProfileTable.HasEffect(scale, PositionCurveSpace.World));
            Assert.AreEqual(inMovement, AnimationProfileTable.HasEffect(scale, PositionCurveSpace.Movement));
        }

        // Таблица против рантайма: значение меняет опорные точки ровно тогда, когда оно показано как действующее
        [Test]
        public void PivotScale_ChangesPath_OnlyWhenHasEffect(
            [Values] PositionCurveType type,
            [Values] PositionCurveSpace space,
            [Values(
                PositionCurveScaleType.AxisX,
                PositionCurveScaleType.AxisY,
                PositionCurveScaleType.AxisBoth,
                PositionCurveScaleType.Distance)]
            PositionCurveScaleType scale)
        {
            bool isShown = IsPositionFieldShown(type, space, nameof(AnimationProfile.positionScaleType));

            AssertPathChange(
                type,
                space,
                profile => profile.positionScaleType = scale,
                isShown && AnimationProfileTable.HasEffect(scale, space));
        }

        [Test]
        public void Mirror_ChangesPath_OnlyWhenShown(
            [Values] PositionCurveType type,
            [Values] PositionCurveSpace space,
            [Values(PositionCurveMirrorType.MirrorX, PositionCurveMirrorType.MirrorY, PositionCurveMirrorType.MirrorBoth)]
            PositionCurveMirrorType mirror)
        {
            AssertPathChange(
                type,
                space,
                profile => profile.positionMirrorType = mirror,
                IsPositionFieldShown(type, space, nameof(AnimationProfile.positionMirrorType)));
        }

        [Test]
        public void Aspect_ChangesPath_OnlyWhenShown(
            [Values] PositionCurveType type,
            [Values] PositionCurveSpace space,
            [Values(PositionCurveAspectType.HorizontalAspect, PositionCurveAspectType.VerticalAspect)]
            PositionCurveAspectType aspect)
        {
            AssertPathChange(
                type,
                space,
                profile => profile.positionAspectType = aspect,
                IsPositionFieldShown(type, space, nameof(AnimationProfile.positionAspectType)));
        }

        private static bool IsPositionFieldShown(PositionCurveType type, PositionCurveSpace space, string field)
        {
            return AnimationProfileTable.GetPositionRows(type, space).Any(row => row.Fields.Contains(field));
        }

        private static void AssertPathChange(
            PositionCurveType type,
            PositionCurveSpace space,
            Action<AnimationProfile> change,
            bool expected)
        {
            // Отрицательные сдвиги - для отражения, не единичные - для масштаба
            var start = new Vector3(1f, 5f, 2f);
            var end = new Vector3(-3f, 2f, 4f);
            var profile = ScriptableObject.CreateInstance<AnimationProfile>();
            profile.positionType = type;
            profile.pivotSpace = space;
            profile.bezierPivot1 = new Vector3(1f, 2f, 3f);
            profile.bezierPivot2 = new Vector3(2f, 1f, -1f);
            var before = profile.GetPath(start, end);
            change(profile);
            var after = profile.GetPath(start, end);
            Object.DestroyImmediate(profile);

            Assert.AreEqual(expected, before.Pivot1 != after.Pivot1, "Pivot 1");
            Assert.AreEqual(expected, before.Pivot2 != after.Pivot2, "Pivot 2");
        }

        // Новое поле профиля должно попасть в таблицу, иначе его не видно в инспекторе
        [Test]
        public void EveryProfileField_IsShownForSomeType()
        {
            var shown = new HashSet<string>
            {
                nameof(AnimationProfile.time),
                nameof(AnimationProfile.scaleType),
                nameof(AnimationProfile.positionType),
                nameof(AnimationProfile.colorType),
                nameof(AnimationProfile.rotationType),
            };
            var rows = AnimationProfileTable.GetScaleRows(ScaleCurveType.Separate)
                .Concat(AnimationProfileTable.GetPositionRows(PositionCurveType.Static, PositionCurveSpace.World))
                .Concat(AnimationProfileTable.GetPositionRows(PositionCurveType.Quadratic, PositionCurveSpace.World))
                .Concat(AnimationProfileTable.GetPositionRows(PositionCurveType.Cubic, PositionCurveSpace.World))
                .Concat(AnimationProfileTable.GetColorRows(ColorCurveType.Colors))
                .Concat(AnimationProfileTable.GetColorRows(ColorCurveType.Gradient))
                .Concat(AnimationProfileTable.GetRotationRows(RotationCurveType.RotateX))
                .Concat(AnimationProfileTable.GetRotationRows(RotationCurveType.RotateWorld));
            shown.UnionWith(rows.SelectMany(row => row.Fields));

            Assert.That(shown, Is.EquivalentTo(GetSerializedFields()));
        }

        private static List<string> GetSerializedFields()
        {
            var profile = ScriptableObject.CreateInstance<AnimationProfile>();
            var fields = new List<string>();
            using (var serialized = new SerializedObject(profile))
            {
                var property = serialized.GetIterator();
                property.NextVisible(enterChildren: true);
                while (property.NextVisible(enterChildren: false))
                    fields.Add(property.name);
            }

            Object.DestroyImmediate(profile);
            return fields;
        }
    }
}
