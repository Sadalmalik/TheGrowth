using System;
using DG.Tweening;
using DG.Tweening.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TheGrowth.Architecture.ProceduralAnim
{
    public partial class AnimationProfile
    {
#region Full Tween

        public Tween GetFullTween(
            Transform      transform,
            Vector3?       target     = null,
            Vector3?       startScale = null,
            Vector3?       endScale   = null,
            SpriteRenderer sprite     = null,
            Image          image      = null)
        {
            var seq = DOTween.Sequence();

            if (transform != null)
            {
                if (startScale.HasValue
                    && endScale.HasValue)
                    Insert(GetScaleCurve(transform, startScale.Value, endScale.Value));
                else if (startScale.HasValue)
                    Insert(GetScaleCurve(transform, startScale.Value));
                else
                    Insert(GetScaleCurve(transform, Vector3.one));

                Insert(GetPositionTween(transform, target));

                Insert(GetRotationTween(transform));
            }

            if (sprite != null)
                Insert(GetColorTween(sprite));

            if (image != null)
                Insert(GetColorTween(image));

            void Insert(Tween tween)
            {
                if (tween != null)
                    seq.Insert(0, tween);
            }
            
            return seq;
        }

#endregion


#region Scale Tweens

        private Vector3 EvaluateScales(float value)
        {
            return new Vector3(
                scaleCurveX.Evaluate(value),
                scaleCurveY.Evaluate(value),
                scaleCurveZ.Evaluate(value));
        }

        public Tween GetScaleCurve(Transform transform, Vector3 startScale)
        {
            if (transform == null)
                throw new ArgumentNullException(nameof(transform));

            switch (scaleType)
            {
                case ScaleCurveType.Uniform:
                    return CreateTween(value => { transform.localScale = startScale * scaleCurveX.Evaluate(value); });

                case ScaleCurveType.Separate:
                    return CreateTween(value => { transform.localScale = Vector3.Scale(startScale, EvaluateScales(value)); });
            }

            return null;
        }

        public Tween GetScaleCurve(Transform transform, Vector3 startScale, Vector3 endScale)
        {
            if (transform == null)
                throw new ArgumentNullException(nameof(transform));

            var delta = endScale - startScale;

            switch (scaleType)
            {
                case ScaleCurveType.Uniform:
                    return CreateTween(value => { transform.localScale = startScale + delta * scaleCurveX.Evaluate(value); });

                case ScaleCurveType.Separate:
                    return CreateTween(
                        value => { transform.localScale = startScale + Vector3.Scale(delta, EvaluateScales(value)); });
            }

            return null;
        }

#endregion


#region Position Tweens

        public Tween GetPositionTween(Transform transform, Vector3? target, Space space = Space.World)
        {
            if (transform == null)
            {
                Debug.LogWarning($"AnimationProfile '{name}': Tween requires transform for tweening! Tween will not be created!");
                return null;
            }

            switch (positionType)
            {
                case PositionCurveType.None:
                    return null;
                case PositionCurveType.Static:
                {
                    if (target.HasValue)
                        Debug.LogWarning($"AnimationProfile '{name}': Static position tween does not requires target transform! It will be ignored");
                    return CreateStaticCurve(transform);
                }
            }

            if (!target.HasValue)
            {
                Debug.LogWarning($"{nameof(AnimationProfile)} '{name}': {positionType} tween requires target");
                return null;
            }

            return CreatePathCurve(transform, target.Value, space);
        }

        // Без учета positionCurve; None и Static - прямая
        public MotionPath GetPath(Vector3 start, Vector3 end)
        {
            var delta = end - start;
            switch (positionType)
            {
                case PositionCurveType.Quadratic:
                    return MotionPath.Quadratic(
                        start,
                        end,
                        (pivotRelativeToStart ? start : end) + ModifyPivot(delta, bezierPivot1));
                case PositionCurveType.Cubic:
                    return MotionPath.Cubic(
                        start,
                        end,
                        start + ModifyPivot(delta, bezierPivot1),
                        end + ModifyPivot(delta, bezierPivot2));
                default:
                    return MotionPath.Linear(start, end);
            }
        }

        // t - доля времени; None и Static - равномерно по прямой
        public Vector3 EvaluatePosition(Vector3 start, Vector3 end, float t)
        {
            bool hasPath = positionType is not (PositionCurveType.None or PositionCurveType.Static);
            return GetPath(start, end).Evaluate(hasPath ? positionCurve.Evaluate(t) : t);
        }

        private Tween CreateStaticCurve(Transform transform)
        {
            var startPosition = transform.localPosition;
            var endPosition   = startPosition + positionShift;

            return CreateTween(
                value => transform.localPosition = Vector3.LerpUnclamped(
                    startPosition,
                    endPosition,
                    positionCurve.Evaluate(value)));
        }

        private Tween CreatePathCurve(Transform transform, Vector3 target, Space space)
        {
            if (space == Space.Self)
            {
                var localStart = transform.localPosition;
                return CreateTween(value => transform.localPosition = EvaluatePosition(localStart, target, value));
            }

            var start = transform.position;
            return CreateTween(value => transform.position = EvaluatePosition(start, target, value));
        }

        private Vector3 ModifyPivot(Vector3 delta, Vector3 pivot)
        {
            if (pivotSpace == PositionCurveSpace.Movement)
            {
                if (positionScaleType == PositionCurveScaleType.Distance)
                    pivot *= delta.magnitude;

                return GetMovementRotation(delta) * pivot;
            }

            ApplyDistanceModification(delta, ref pivot);

            switch (positionAspectType)
            {
                case PositionCurveAspectType.HorizontalAspect:
                    ApplyCurveHorizontalAspect(delta, ref pivot);
                    break;
                case PositionCurveAspectType.VerticalAspect:
                    ApplyCurveVerticalAspect(delta, ref pivot);
                    break;
            }

            ApplyMirrorModification(delta, ref pivot);
            return pivot;
        }

        private const float MinMovement = 0.0001f;

        // Движение вертикальное или на месте - опорные точки остаются в осях мира
        private static Quaternion GetMovementRotation(Vector3 delta)
        {
            delta.y = 0f;
            return delta.sqrMagnitude > MinMovement * MinMovement
                ? Quaternion.LookRotation(delta, Vector3.up)
                : Quaternion.identity;
        }

        private void ApplyMirrorModification(Vector3 delta, ref Vector3 pivot)
        {
            switch (positionMirrorType)
            {
                case PositionCurveMirrorType.MirrorX:
                    if (delta.x < 0) pivot.x = -pivot.x;
                    break;
                case PositionCurveMirrorType.MirrorY:
                    if (delta.y < 0) pivot.y = -pivot.y;
                    break;
                case PositionCurveMirrorType.MirrorBoth:
                    if (delta.x < 0) pivot.x = -pivot.x;
                    if (delta.y < 0) pivot.y = -pivot.y;
                    break;
            }
        }

        private void ApplyDistanceModification(Vector3 delta, ref Vector3 pivot)
        {
            switch (positionScaleType)
            {
                case PositionCurveScaleType.AxisX:
                    pivot.x *= Mathf.Abs(delta.x);
                    break;
                case PositionCurveScaleType.AxisY:
                    pivot.y *= Mathf.Abs(delta.y);
                    break;
                case PositionCurveScaleType.AxisBoth:
                    pivot.x *= Mathf.Abs(delta.x);
                    pivot.y *= Mathf.Abs(delta.y);
                    break;
                case PositionCurveScaleType.Distance:
                    pivot *= delta.magnitude;
                    break;
            }
        }

        private void ApplyCurveHorizontalAspect(Vector3 delta, ref Vector3 pivot)
        {
            float dx  = delta.x;
            float dy  = delta.y;
            float adx = Mathf.Abs(dx);

            if (adx > 0)
            {
                float k = dy / adx;
                pivot.y += k * pivot.x;
            }
        }

        private void ApplyCurveVerticalAspect(Vector3 delta, ref Vector3 pivot)
        {
            float dx  = delta.x;
            float dy  = delta.y;
            float ady = Mathf.Abs(dy);
            if (ady > 0)
            {
                float k = dx / ady;
                pivot.x += k * pivot.y;
            }
        }

#endregion


#region Color Tween

        public Tween GetColorTween(SpriteRenderer sprite)
        {
            switch (colorType)
            {
                case ColorCurveType.None:
                    return null;
                case ColorCurveType.Colors:
                    return CreateTween(
                        value => sprite.color = Color.LerpUnclamped(startColor, endColor, colorCurve.Evaluate(value)));
                case ColorCurveType.Gradient:
                    return CreateTween(value => { sprite.color = gradient.Evaluate(colorCurve.Evaluate(value)); });
            }

            return null;
        }

        public Tween GetColorTween(Image image)
        {
            switch (colorType)
            {
                case ColorCurveType.None:
                    return null;
                case ColorCurveType.Colors:
                    return CreateTween(
                        value => image.color = Color.LerpUnclamped(startColor, endColor, colorCurve.Evaluate(value)));
                case ColorCurveType.Gradient:
                    return CreateTween(value => { image.color = gradient.Evaluate(colorCurve.Evaluate(value)); });
            }

            return null;
        }

#endregion


#region Rotation Tween

        // target - локальный поворот цели для ToTarget; не задан - поворота нет
        public Tween GetRotationTween(Transform transform, Quaternion? target = null)
        {
            var start = transform.localRotation;
            switch (rotationType)
            {
                case RotationCurveType.RotateX:
                    return CreateAxisRotation(transform, start, Vector3.right);
                case RotationCurveType.RotateY:
                    return CreateAxisRotation(transform, start, Vector3.up);
                case RotationCurveType.RotateZ:
                    return CreateAxisRotation(transform, start, Vector3.forward);
                case RotationCurveType.RotateWorld:
                {
                    var origin = rotationRelative ? start : Quaternion.identity;
                    return CreateTween(
                        value =>
                        {
                            var angle = Vector3.LerpUnclamped(startAngleFull, endAngleFull, angleCurve.Evaluate(value));
                            transform.localRotation = origin * Quaternion.Euler(angle);
                        });
                }
                case RotationCurveType.ToTarget:
                {
                    if (!target.HasValue)
                        return null;

                    var end = target.Value;
                    return CreateTween(value => transform.localRotation = EvaluateRotation(start, end, value));
                }
                default:
                    return null;
            }
        }

        // t - доля времени; тип не ToTarget - поворот равномерный
        public Quaternion EvaluateRotation(Quaternion start, Quaternion end, float t)
        {
            var value = rotationType == RotationCurveType.ToTarget ? angleCurve.Evaluate(t) : t;
            return Quaternion.SlerpUnclamped(start, end, value);
        }

        // Без rotationRelative углы двух других осей остаются начальными
        private Tween CreateAxisRotation(Transform transform, Quaternion start, Vector3 axis)
        {
            var origin = start.eulerAngles;
            origin -= Vector3.Scale(origin, axis);
            return CreateTween(
                value =>
                {
                    var angle = Mathf.LerpUnclamped(startAngle, endAngle, angleCurve.Evaluate(value));
                    transform.localRotation = rotationRelative
                        ? start * Quaternion.AngleAxis(angle, axis)
                        : Quaternion.Euler(origin + axis * angle);
                });
        }

#endregion


#region Internal stuff

        // Ease по умолчанию из настроек DOTween исказил бы кривые профиля
        private Tween CreateTween(DOSetter<float> setter)
        {
            return DOTween.To(() => 0f, setter, 1f, time).SetEase(Ease.Linear);
        }

#endregion
    }
}
