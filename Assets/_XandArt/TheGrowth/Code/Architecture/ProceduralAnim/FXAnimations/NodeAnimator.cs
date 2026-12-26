using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace TheGrowth.Architecture.ProceduralAnim
{
    /// <summary>
    /// Анимации одного узла по профилям; профиль может быть не задан (null): реакции нет, перемещение линейное. На узле одна
    /// анимация: новая прерывает прежнюю. Результат - true, если доиграла, false, если прервана; отмена токена бросает
    /// <see cref="OperationCanceledException"/>. Цепочка: <c>if (!await ...) return;</c>.
    /// </summary>
    public sealed class NodeAnimator
    {
        private readonly Transform m_Node;
        private Playback m_Current;

        public bool IsPlaying => m_Current != null;

        // Перемещение ждет своей задержки, узел еще стоит
        public bool IsDelayed => m_Current is { } current && current.Tween.Elapsed() < current.Delay;

        public NodeAnimator(Transform node)
        {
            m_Node = node != null ? node : throw new ArgumentNullException(nameof(node));
        }

        // Узел возвращается в исходное состояние и по окончании, и при прерывании
        public async UniTask<bool> React(AnimationProfile profile, CancellationToken token, bool loop = false)
        {
            token.ThrowIfCancellationRequested();
            if (profile == null)
                return true;

            var interrupted = Detach();
            var position = m_Node.localPosition;
            var rotation = m_Node.localRotation;
            var scale = m_Node.localScale;
            var tween = profile.GetFullTween(m_Node, startScale: scale);

            // Пустой профиль - нулевая длительность: повторять нечего
            tween.SetLoops(loop && tween.Duration(includeLoops: false) > 0f ? -1 : 1);

            Action restore = () => SetPose(position, rotation, scale);
            return await Play(tween, restore, restore, interrupted, token);
        }

        private void SetPose(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            m_Node.SetLocalPositionAndRotation(position, rotation);
            m_Node.localScale = scale;
        }

        // Цель - в координатах родителя; масштаб по кривой профиля - абсолютный, без кривой - 1; delay - секунды, узел пока стоит
        public async UniTask<bool> MoveTo(
            AnimationProfile profile,
            Vector3 position,
            Quaternion rotation,
            float defaultTime,
            CancellationToken token,
            float delay = 0f)
        {
            token.ThrowIfCancellationRequested();
            var interrupted = Detach();

            var time = profile != null ? profile.time : defaultTime;
            if (time <= 0f && delay <= 0f)
            {
                SetPose(position, rotation, Vector3.one);
                interrupted?.TrySetResult(false);
                return true;
            }

            var move = GetMove(profile, position);
            var turn = profile != null ? profile.GetRotationTween(m_Node, rotation) : null;
            var scale = profile != null ? profile.GetScaleCurve(m_Node, Vector3.one) : null;

            var sequence = DOTween.Sequence();
            sequence.Insert(delay, move ?? m_Node.DOLocalMove(position, time).SetEase(Ease.Linear));
            sequence.Insert(delay, turn ?? m_Node.DOLocalRotateQuaternion(rotation, time).SetEase(Ease.Linear));
            sequence.Insert(delay, scale ?? m_Node.DOScale(Vector3.one, time).SetEase(Ease.Linear));

            return await Play(
                sequence,
                () => m_Node.SetLocalPositionAndRotation(position, rotation),
                null,
                interrupted,
                token,
                delay);
        }

        // Реакция сразу возвращает узел, перемещение оставляет, где был
        public void Stop()
        {
            Detach()?.TrySetResult(false);
        }

        private Tween GetMove(AnimationProfile profile, Vector3 position)
        {
            if (profile == null || profile.positionType == PositionCurveType.None)
                return null;

            if (profile.positionType == PositionCurveType.Static)
            {
                Debug.LogWarning($"{nameof(AnimationProfile)} '{profile.name}': Static position can't move to a target", profile);
                return null;
            }

            return profile.GetPositionTween(m_Node, position, Space.Self);
        }

        // interrupted - ожидание прежней анимации: завершается, когда новая уже на узле
        private async UniTask<bool> Play(
            Tween tween,
            Action onComplete,
            Action onInterrupt,
            UniTaskCompletionSource<bool> interrupted,
            CancellationToken token,
            float delay = 0f)
        {
            var playback = m_Current = new Playback(tween, onInterrupt, delay);
            tween
                .SetLink(m_Node.gameObject)
                .OnComplete(() => HandleComplete(playback, onComplete))
                .OnKill(() => HandleKill(playback));
            interrupted?.TrySetResult(false);

            bool isCompleted;
            using (token.Register(Stop))
                isCompleted = await playback.Completion.Task;

            token.ThrowIfCancellationRequested();
            return isCompleted;
        }

        private void HandleComplete(Playback playback, Action onComplete)
        {
            m_Current = null;
            onComplete();
            playback.Completion.TrySetResult(true);
        }

        private void HandleKill(Playback playback)
        {
            // Прерванные через Detach уже сняты с узла, остается только уничтожение узла
            if (m_Current != playback)
                return;

            m_Current = null;
            playback.Completion.TrySetResult(false);
        }

        // OnKill внутри обновления DOTween приходит позже, поэтому узел возвращается здесь
        private UniTaskCompletionSource<bool> Detach()
        {
            var playback = m_Current;
            if (playback == null)
                return null;

            m_Current = null;
            playback.Tween.Kill();
            if (m_Node != null)
                playback.OnInterrupt?.Invoke();

            return playback.Completion;
        }

        private sealed class Playback
        {
            public Tween Tween { get; }

            public Action OnInterrupt { get; }

            public float Delay { get; }

            public UniTaskCompletionSource<bool> Completion { get; } = new UniTaskCompletionSource<bool>();

            public Playback(Tween tween, Action onInterrupt, float delay)
            {
                Tween = tween;
                OnInterrupt = onInterrupt;
                Delay = delay;
            }
        }
    }
}
