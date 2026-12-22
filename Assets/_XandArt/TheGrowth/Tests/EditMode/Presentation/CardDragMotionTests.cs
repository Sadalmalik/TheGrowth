using NUnit.Framework;
using TheGrowth.Presentation.Cards;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Presentation
{
    // Движение перетаскиваемой карты: запаздывание, догон, наклон по направлению движения
    public sealed class CardDragMotionTests
    {
        private const float Step = 1f / 60f;

        private static readonly Pose Start = new Pose(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));

        private readonly CardDragSettings m_Settings = new CardDragSettings();

        [Test]
        public void Follows_AndStops()
        {
            var motion = new CardDragMotion(m_Settings, Start);
            var target = new Vector3(3f, 1.5f, 2f);

            Run(motion, target, 120);

            Assert.Less(Vector3.Distance(target, motion.Pose.position), 0.01f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, motion.Tilt), 0.5f, "a resting card is not tilted");
            Assert.Less(Quaternion.Angle(Quaternion.identity, motion.Pose.rotation), 0.1f, "flat above the field");
        }

        // Указатель движется с одной скоростью: вначале карта отстает сильнее
        [Test]
        public void LagIsLarger_AtStart()
        {
            var early = new CardDragMotion(m_Settings, Start);
            Run(early, Vector3.right, 3);

            var late = new CardDragMotion(m_Settings, Start);
            Run(late, Vector3.zero, 60);
            Run(late, Vector3.right, 3);

            Assert.Less(early.Pose.position.x, late.Pose.position.x);
        }

        [TestCase(1f, 0f)]
        [TestCase(-1f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(0f, -1f)]
        public void Tilt_LeadingEdgeDown_WithinLimit(float x, float z)
        {
            var motion = new CardDragMotion(m_Settings, Start);
            var direction = new Vector3(x, 0f, z);

            Run(motion, direction * 100f, 15);

            Assert.Less((motion.Tilt * direction).y, -0.05f);
            Assert.LessOrEqual(Quaternion.Angle(Quaternion.identity, motion.Tilt), m_Settings.MaxTilt + 0.1f);
        }

        private static void Run(CardDragMotion motion, Vector3 target, int steps)
        {
            for (var i = 0; i < steps; i++)
                motion.Update(target, Step);
        }
    }
}
