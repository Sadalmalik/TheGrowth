using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.ProceduralAnim;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.PlayMode.Animations
{
    /// <summary>
    /// Анимации узла (<see cref="NodeAnimator"/>): перемещение с профилем и без, точная цель, задержка, реакция возвращает
    /// узел, повтор, прерывание (в том числе из обновления DOTween), отмена, уничтожение узла, цепочка.
    /// </summary>
    public sealed class NodeAnimatorTests
    {
        private const float Duration = 0.1f;

        private static readonly Vector3 Target = new Vector3(1f, 2f, 3f);
        private static readonly Quaternion TargetRotation = Quaternion.Euler(0f, 30f, 0f);

        private readonly List<Object> m_Objects = new List<Object>();
        private AnimationProfile m_Profile;
        private Transform m_Node;
        private NodeAnimator m_Animator;

        [SetUp]
        public void SetUp()
        {
            m_Profile = CreateProfile();
            m_Node = CreateNode();
            m_Animator = new NodeAnimator(m_Node);
        }

        [TearDown]
        public void TearDown()
        {
            m_Animator.Stop();
            foreach (var item in m_Objects)
                Object.Destroy(item);

            m_Objects.Clear();
        }

        [UnityTest]
        public IEnumerator MoveTo_NoProfile_ReachesTarget()
        {
            return UniTask.ToCoroutine(
                async () =>
                {
                    m_Node.localScale = Vector3.one * 1.5f;
                    Assert.That(await Move(null, Target), Is.True);
                    AssertAtTarget();
                    Assert.That(m_Node.localScale, Is.EqualTo(Vector3.one));
                });
        }

        // Длительность 0 задержку не отменяет
        [UnityTest]
        public IEnumerator MoveTo_Delay_StandsThenMoves([Values(0f, Duration)] float time)
        {
            m_Profile.time = time;
            return UniTask.ToCoroutine(
                async () =>
                {
                    var start = Time.time;
                    var move = m_Animator
                        .MoveTo(m_Profile, Target, TargetRotation, Duration, CancellationToken.None, Duration)
                        .Preserve();
                    Assert.That(m_Animator.IsDelayed, Is.True);
                    while (m_Animator.IsDelayed)
                    {
                        Assert.That(m_Node.localPosition, Is.EqualTo(Vector3.zero));
                        await UniTask.Yield();
                    }

                    Assert.That(await move, Is.True);
                    Assert.That(Time.time - start, Is.GreaterThanOrEqualTo(Duration + time - 0.001f));
                    AssertAtTarget();
                });
        }

        [UnityTest]
        public IEnumerator MoveTo_InterruptedDelay_NewMoveStartsAtOnce()
        {
            return UniTask.ToCoroutine(
                async () =>
                {
                    var delayed = m_Animator
                        .MoveTo(null, new Vector3(-5f, 0f, 0f), TargetRotation, Duration, CancellationToken.None, 10f)
                        .Preserve();
                    await UniTask.DelayFrame(2);
                    var move = Move(null, Target).Preserve();
                    Assert.That(m_Animator.IsDelayed, Is.False);
                    Assert.That(await delayed, Is.False);
                    Assert.That(await move, Is.True);
                    AssertAtTarget();
                });
        }

        // Кривая не доходит до 1: узел все равно ставится точно в цель
        [UnityTest]
        public IEnumerator MoveTo_Profile_ReachesTargetExactly(
            [Values(PositionCurveType.None, PositionCurveType.Linear, PositionCurveType.Quadratic, PositionCurveType.Cubic)]
            PositionCurveType type)
        {
            m_Profile.positionType = type;
            m_Profile.positionCurve = AnimationCurve.Linear(0f, 0f, 1f, 0.5f);
            return UniTask.ToCoroutine(
                async () =>
                {
                    Assert.That(await Move(m_Profile, Target), Is.True);
                    AssertAtTarget();
                });
        }

        [UnityTest]
        public IEnumerator MoveTo_ProfileWithoutPath_TakesProfileTime()
        {
            return UniTask.ToCoroutine(
                async () =>
                {
                    var start = Time.time;
                    await m_Animator.MoveTo(m_Profile, Target, TargetRotation, 5f, CancellationToken.None);
                    Assert.That(Time.time - start, Is.LessThan(2f));
                    AssertAtTarget();
                });
        }

        [UnityTest]
        public IEnumerator React_NoProfile_Nothing()
        {
            return UniTask.ToCoroutine(
                async () =>
                {
                    Assert.That(await m_Animator.React(null, CancellationToken.None), Is.True);
                    Assert.That(m_Animator.IsPlaying, Is.False);
                });
        }

        [UnityTest]
        public IEnumerator React_RestoresNode()
        {
            SetBounce();
            m_Node.localScale = Vector3.one * 2f;
            return UniTask.ToCoroutine(
                async () =>
                {
                    Assert.That(await m_Animator.React(m_Profile, CancellationToken.None), Is.True);
                    Assert.That(m_Node.localScale, Is.EqualTo(Vector3.one * 2f));
                });
        }

        [UnityTest]
        public IEnumerator Stop_Loop_RestoresAtOnce()
        {
            SetBounce();
            return UniTask.ToCoroutine(
                async () =>
                {
                    var loop = m_Animator.React(m_Profile, CancellationToken.None, loop: true);
                    await UniTask.Delay(TimeSpan.FromSeconds(Duration * 2.5f));
                    Assert.That(loop.Status, Is.EqualTo(UniTaskStatus.Pending), "the loop goes on");
                    Assert.That(m_Node.localScale, Is.Not.EqualTo(Vector3.one));

                    m_Animator.Stop();

                    Assert.That(m_Node.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(await loop, Is.False);
                });
        }

        // Продолжение доигравшей анимации идет внутри обновления DOTween: узел с повтором все равно возвращается сразу
        [UnityTest]
        public IEnumerator React_FromTweenUpdate_KeepsBase()
        {
            SetBounce();
            var other = new NodeAnimator(CreateNode());
            return UniTask.ToCoroutine(
                async () =>
                {
                    var loop = m_Animator.React(m_Profile, CancellationToken.None, loop: true);
                    await other.MoveTo(null, Target, TargetRotation, Duration * 1.5f, CancellationToken.None);
                    Assert.That(await m_Animator.React(m_Profile, CancellationToken.None), Is.True);
                    Assert.That(await loop, Is.False);
                    Assert.That(m_Node.localScale, Is.EqualTo(Vector3.one));
                });
        }

        [UnityTest]
        public IEnumerator Chain_Interrupted_NewAnimationWins()
        {
            return UniTask.ToCoroutine(
                async () =>
                {
                    var chain = MoveAndReturn(new Vector3(-5f, 0f, 0f));
                    await UniTask.DelayFrame(2);
                    Assert.That(await Move(null, Target), Is.True);
                    Assert.That(await chain, Is.False);
                    await UniTask.Delay(TimeSpan.FromSeconds(Duration * 2f));
                    AssertAtTarget();
                });
        }

        private async UniTask<bool> MoveAndReturn(Vector3 position)
        {
            return await m_Animator.MoveTo(null, position, TargetRotation, 1f, CancellationToken.None)
                && await m_Animator.MoveTo(null, Vector3.zero, TargetRotation, Duration, CancellationToken.None);
        }

        [UnityTest]
        public IEnumerator Chain_MoveThenReact()
        {
            SetBounce();
            return UniTask.ToCoroutine(
                async () =>
                {
                    await Move(null, Target);
                    Assert.That(await m_Animator.React(m_Profile, CancellationToken.None), Is.True);
                    AssertAtTarget();
                    Assert.That(m_Node.localScale, Is.EqualTo(Vector3.one));
                });
        }

        [UnityTest]
        public IEnumerator Cancel_StopsAndThrows()
        {
            return UniTask.ToCoroutine(
                async () =>
                {
                    using var source = new CancellationTokenSource();
                    var move = m_Animator.MoveTo(null, Target, Quaternion.identity, 10f, source.Token);
                    await UniTask.DelayFrame(2);
                    source.Cancel();
                    var (isCanceled, _) = await move.SuppressCancellationThrow();
                    Assert.That(isCanceled, Is.True);
                    var position = m_Node.localPosition;
                    await UniTask.DelayFrame(3);
                    Assert.That(m_Node.localPosition, Is.EqualTo(position));
                });
        }

        [UnityTest]
        public IEnumerator NodeDestroyed_CompletesWaiting()
        {
            return UniTask.ToCoroutine(
                async () =>
                {
                    var node = CreateNode();
                    var move = new NodeAnimator(node).MoveTo(null, Target, Quaternion.identity, 10f, CancellationToken.None);
                    await UniTask.DelayFrame(2);
                    Object.Destroy(node.gameObject);
                    bool isCompleted = await move.Timeout(TimeSpan.FromSeconds(2f));
                    Assert.That(isCompleted, Is.False);
                });
        }

        private UniTask<bool> Move(AnimationProfile profile, Vector3 position)
        {
            return m_Animator.MoveTo(profile, position, TargetRotation, Duration, CancellationToken.None);
        }

        private void SetBounce()
        {
            m_Profile.scaleType = ScaleCurveType.Uniform;
            m_Profile.scaleCurveX = new AnimationCurve(
                new Keyframe(0f, 1.1f),
                new Keyframe(0.5f, 1.5f),
                new Keyframe(1f, 1.2f));
        }

        private AnimationProfile CreateProfile()
        {
            var profile = ScriptableObject.CreateInstance<AnimationProfile>();
            profile.time = Duration;
            m_Objects.Add(profile);
            return profile;
        }

        // Узел под сдвинутым и повернутым родителем
        private Transform CreateNode()
        {
            var parent = new GameObject("Parent");
            m_Objects.Add(parent);
            parent.transform.SetPositionAndRotation(new Vector3(5f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
            var node = new GameObject("Node").transform;
            node.SetParent(parent.transform, worldPositionStays: false);
            return node;
        }

        private void AssertAtTarget()
        {
            Assert.That(Vector3.Distance(m_Node.localPosition, Target), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(m_Node.localRotation, TargetRotation), Is.LessThan(0.1f));
        }
    }
}
