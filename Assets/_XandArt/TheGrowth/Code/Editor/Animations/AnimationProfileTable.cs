using System;
using System.Collections.Generic;
using TheGrowth.Architecture.ProceduralAnim;

namespace TheGrowth.EditorTools.Animations
{
    /// <summary>
    /// Какие поля <see cref="AnimationProfile"/> действуют при выбранных типах операций - в порядке показа. Пространство
    /// опорных точек <c>null</c> - у выделенных профилей оно разное.
    /// </summary>
    public static class AnimationProfileTable
    {
        private static readonly string[] WorldAxes = { "X", "Y", "Z" };
        private static readonly string[] MovementAxes = { "Side", "Up", "Fwd" };

        public static IReadOnlyList<AnimationProfileRow> GetScaleRows(ScaleCurveType type)
        {
            switch (type)
            {
                case ScaleCurveType.Uniform:
                    return new[] { new AnimationProfileRow("Curve", nameof(AnimationProfile.scaleCurveX)) };
                case ScaleCurveType.Separate:
                    return new[]
                    {
                        new AnimationProfileRow("Curve X", nameof(AnimationProfile.scaleCurveX)),
                        new AnimationProfileRow("Curve Y", nameof(AnimationProfile.scaleCurveY)),
                        new AnimationProfileRow("Curve Z", nameof(AnimationProfile.scaleCurveZ)),
                    };
                default:
                    return Array.Empty<AnimationProfileRow>();
            }
        }

        public static IReadOnlyList<AnimationProfileRow> GetPositionRows(PositionCurveType type, PositionCurveSpace? space)
        {
            var rows = new List<AnimationProfileRow>();
            switch (type)
            {
                case PositionCurveType.None:
                    return rows;
                case PositionCurveType.Static:
                    rows.Add(new AnimationProfileRow("Shift", nameof(AnimationProfile.positionShift)));
                    break;
                case PositionCurveType.Quadratic:
                    rows.Add(new AnimationProfileRow("Pivot", nameof(AnimationProfile.bezierPivot1)));
                    rows.Add(new AnimationProfileRow("Pivot from", nameof(AnimationProfile.pivotRelativeToStart)));
                    AddPivotRows(rows, space);
                    break;
                case PositionCurveType.Cubic:
                    rows.Add(new AnimationProfileRow("Pivot 1", nameof(AnimationProfile.bezierPivot1)));
                    rows.Add(new AnimationProfileRow("Pivot 2", nameof(AnimationProfile.bezierPivot2)));
                    AddPivotRows(rows, space);
                    break;
            }

            rows.Add(new AnimationProfileRow("Curve", nameof(AnimationProfile.positionCurve)));
            return rows;
        }

        private static void AddPivotRows(List<AnimationProfileRow> rows, PositionCurveSpace? space)
        {
            rows.Add(new AnimationProfileRow("Pivot space", nameof(AnimationProfile.pivotSpace)));
            rows.Add(new AnimationProfileRow("Pivot scale", nameof(AnimationProfile.positionScaleType)));
            if (space != PositionCurveSpace.World)
                return;

            rows.Add(new AnimationProfileRow("Mirror", nameof(AnimationProfile.positionMirrorType)));
            rows.Add(new AnimationProfileRow("Aspect", nameof(AnimationProfile.positionAspectType)));
        }

        public static IReadOnlyList<AnimationProfileRow> GetColorRows(ColorCurveType type)
        {
            var curve = new AnimationProfileRow("Curve", nameof(AnimationProfile.colorCurve));
            switch (type)
            {
                case ColorCurveType.Colors:
                    return new[]
                    {
                        new AnimationProfileRow(
                            "Start → End",
                            nameof(AnimationProfile.startColor),
                            nameof(AnimationProfile.endColor)),
                        curve,
                    };
                case ColorCurveType.Gradient:
                    return new[] { new AnimationProfileRow("Gradient", nameof(AnimationProfile.gradient)), curve };
                default:
                    return Array.Empty<AnimationProfileRow>();
            }
        }

        public static IReadOnlyList<AnimationProfileRow> GetRotationRows(RotationCurveType type)
        {
            var relative = new AnimationProfileRow("Relative", nameof(AnimationProfile.rotationRelative));
            var curve = new AnimationProfileRow("Curve", nameof(AnimationProfile.angleCurve));
            switch (type)
            {
                case RotationCurveType.RotateX:
                case RotationCurveType.RotateY:
                case RotationCurveType.RotateZ:
                    return new[]
                    {
                        new AnimationProfileRow("Angle", nameof(AnimationProfile.startAngle), nameof(AnimationProfile.endAngle)),
                        relative,
                        curve,
                    };
                case RotationCurveType.RotateWorld:
                    return new[]
                    {
                        new AnimationProfileRow("From", nameof(AnimationProfile.startAngleFull)),
                        new AnimationProfileRow("To", nameof(AnimationProfile.endAngleFull)),
                        relative,
                        curve,
                    };
                case RotationCurveType.ToTarget:
                    return new[] { curve };
                default:
                    return Array.Empty<AnimationProfileRow>();
            }
        }

        public static IReadOnlyList<string> GetPivotAxes(PositionCurveSpace? space)
        {
            return space == PositionCurveSpace.Movement ? MovementAxes : WorldAxes;
        }

        // В осях движения масштаб по осям мира не применяется
        public static bool HasEffect(PositionCurveScaleType scale, PositionCurveSpace? space)
        {
            return space != PositionCurveSpace.Movement
                || scale is PositionCurveScaleType.None or PositionCurveScaleType.Distance;
        }
    }
}
