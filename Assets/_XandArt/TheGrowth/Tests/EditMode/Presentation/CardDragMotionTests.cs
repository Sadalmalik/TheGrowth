using NUnit.Framework;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.Presentation.Cards;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Presentation
{
    // Движение перетаскиваемой карты: долет к движущемуся указателю, точное следование, переход между ними, наклон
    public sealed class CardDragMotionTests
    {
        private const float Step = 1f / 60f;
        private const float TakeTime = 0.2f;
        private const float StartScale = 0.26f;

        // Кадры долета с запасом на погрешность
        private const int TakeSteps = 13;
        private const int HalfTakeSteps = 6;

        private static readonly Pose Start = new Pose(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
        private static readonly Vector3 Target = new Vector3(3f, 1.5f, 2f);

        private readonly CardDragSettings m_Settings = new CardDragSettings();
        private AnimationProfile m_Profile;

        [SetUp]
        public void SetUp()
        {
            m_Profile = ScriptableObject.CreateInstance<AnimationProfile>();
            m_Profile.time = TakeTime;
            m_Profile.positionType = PositionCurveType.Linear;
            // Замедление к концу, как у профиля проекта
            m_Profile.positionCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 2.2f), new Keyframe(1f, 1f, 0f, 0f));
            m_Profile.rotationType = RotationCurveType.ToTarget;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Profile);
        }

        [Test]
        public void Take_StartsAtCard_ApproachesMovingPointer([Values] bool hasProfile)
        {
            var motion = CreateMotion(hasProfile);
            motion.Update(Target, 0.0001f);
            Assert.Less(Vector3.Distance(Start.position, motion.Pose.position), 0.01f);

            var target = Target;
            var distance = Vector3.Distance(target, motion.Pose.position);
            for (var i = 0; i < TakeSteps; i++)
            {
                target += Vector3.right * (5f * Step);
                motion.Update(target, Step);

                var next = Vector3.Distance(target, motion.Pose.position);
                Assert.Less(next, distance, $"step {i}");
                distance = next;
                if (distance == 0f)
                    break;
            }

            Assert.AreEqual(target, motion.Pose.position);
        }

        [Test]
        public void Take_PointerJumps_ProgressKept()
        {
            var motion = CreateMotion(hasProfile: false);
            Run(motion, Vector3.left * 5f, HalfTakeSteps - 1);

            motion.Update(Target, Step);

            var expected = Vector3.Lerp(Start.position, Target, 0.5f);
            Assert.Less(Vector3.Distance(expected, motion.Pose.position), 0.001f);
            Assert.AreEqual(45f, Quaternion.Angle(Quaternion.identity, motion.Pose.rotation), 0.1f);
        }

        [Test]
        public void Take_PathOfProfile()
        {
            m_Profile.positionType = PositionCurveType.Quadratic;
            m_Profile.pivotRelativeToStart = true;
            m_Profile.bezierPivot1 = Vector3.up * 5f;
            var motion = CreateMotion(hasProfile: true);

            Run(motion, Target, HalfTakeSteps);

            Assert.Greater(motion.Pose.position.y, Target.y, "an arc over the straight line");
        }

        // Без типа перемещения кривая пути не действует
        [Test]
        public void Take_ProfileWithoutPath_Linear(
            [Values(PositionCurveType.None, PositionCurveType.Static)] PositionCurveType type)
        {
            m_Profile.positionType = type;
            var motion = CreateMotion(hasProfile: true);

            Run(motion, Target, HalfTakeSteps);

            var expected = Vector3.Lerp(Start.position, Target, 0.5f);
            Assert.Less(Vector3.Distance(expected, motion.Pose.position), 0.001f);
        }

        [Test]
        public void AfterTake_ExactlyAtPointer_SameFrame([Values] bool hasProfile)
        {
            var motion = CreateMotion(hasProfile);
            Run(motion, Target, TakeSteps);

            foreach (var offset in new[] { Vector3.zero, Vector3.right * 4f, Vector3.back * 7f, Vector3.left * 0.01f })
            {
                motion.Update(Target + offset, Step);

                Assert.AreEqual(Target + offset, motion.Pose.position);
                Assert.AreEqual(Quaternion.identity, motion.Pose.rotation);
            }
        }

        [Test]
        public void TakeEnds_PointerMoves_NoJump()
        {
            const float TargetStep = 10f * Step;
            var motion = CreateMotion(hasProfile: true);
            var target = Target;
            for (var i = 1; i <= TakeSteps * 2; i++)
            {
                target += Vector3.right * TargetStep;
                var previous = motion.Pose.position;
                motion.Update(target, Step);

                if (i >= TakeSteps - 2)
                    Assert.Less(Vector3.Distance(previous, motion.Pose.position), TargetStep * 2f, $"step {i}");
            }
        }

        [Test]
        public void ZeroTime_AtOnceUnderPointer([Values] bool hasProfile)
        {
            m_Profile.time = 0f;
            var motion = CreateMotion(hasProfile, defaultTime: 0f);

            motion.Update(Target, Step);

            Assert.AreEqual(new Pose(Target, Quaternion.identity), motion.Pose);
        }

        [Test]
        public void Take_ScaleGrowsToOne([Values] bool hasProfile)
        {
            var motion = CreateMotion(hasProfile);
            Assert.AreEqual(StartScale, motion.Scale);

            Run(motion, Target, HalfTakeSteps);
            Assert.AreEqual((StartScale + 1f) / 2f, motion.Scale, 0.001f);

            Run(motion, Target, TakeSteps);
            Assert.AreEqual(1f, motion.Scale);
        }

        // Во время долета и после него
        [Test]
        public void Tilt_LeadingEdgeDown_WithinLimit(
            [Values(-1f, 1f)] float sign,
            [Values] bool isSideways,
            [Values(HalfTakeSteps, TakeSteps * 3)] int steps)
        {
            var motion = CreateMotion(hasProfile: true);
            var direction = (isSideways ? Vector3.right : Vector3.forward) * sign;
            for (var i = 1; i <= steps; i++)
                motion.Update(direction * (100f * Step * i), Step);

            Assert.Less((motion.Tilt * direction).y, -0.05f);
            Assert.LessOrEqual(Quaternion.Angle(Quaternion.identity, motion.Tilt), m_Settings.MaxTilt + 0.1f);
        }

        // Линейный долет обрывает скорость карты сразу, рывок указателя - на один кадр
        [Test]
        public void Tilt_IsSmooth_AndFades()
        {
            var motion = CreateMotion(hasProfile: false);
            var tilt = motion.Tilt;
            for (var i = 0; i < 120; i++)
            {
                motion.Update(i < 30 ? Target : Target + Vector3.right * 5f, Step);

                Assert.Less(Quaternion.Angle(tilt, motion.Tilt), m_Settings.MaxTilt * 0.2f, $"step {i}");
                tilt = motion.Tilt;
            }

            Assert.Less(Quaternion.Angle(Quaternion.identity, motion.Tilt), 0.5f, "a resting card is not tilted");
        }

        private CardDragMotion CreateMotion(bool hasProfile, float defaultTime = TakeTime)
        {
            return new CardDragMotion(m_Settings, hasProfile ? m_Profile : null, defaultTime, Start, StartScale);
        }

        private static void Run(CardDragMotion motion, Vector3 target, int steps)
        {
            for (var i = 0; i < steps; i++)
                motion.Update(target, Step);
        }
    }
}
