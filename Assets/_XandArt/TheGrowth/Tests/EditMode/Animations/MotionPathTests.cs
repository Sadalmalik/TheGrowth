using NUnit.Framework;
using TheGrowth.Architecture.ProceduralAnim;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Animations
{
    /// <summary>
    /// Кривые перемещения профиля (<see cref="AnimationProfile.GetPath"/>): концы кривой, опорные точки в осях мира и в
    /// осях движения, масштаб по расстоянию.
    /// </summary>
    public sealed class MotionPathTests
    {
        private AnimationProfile m_Profile;

        [SetUp]
        public void SetUp()
        {
            m_Profile = ScriptableObject.CreateInstance<AnimationProfile>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Profile);
        }

        [Test]
        public void Path_StartsAndEndsAtPoints(
            [Values] PositionCurveType type,
            [Values] PositionCurveSpace space)
        {
            m_Profile.positionType = type;
            m_Profile.pivotSpace = space;
            m_Profile.bezierPivot1 = new Vector3(1f, 2f, 3f);
            m_Profile.bezierPivot2 = new Vector3(-3f, 1f, 2f);
            var start = new Vector3(1f, 0f, 5f);
            var end = new Vector3(-4f, 1f, 2f);

            var path = m_Profile.GetPath(start, end);

            AssertEqual(start, path.Evaluate(0f));
            AssertEqual(end, path.Evaluate(1f));
        }

        // Вбок, вверх и вперед от направления: одинаковая дуга в любую сторону поля
        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        [TestCase(0f, -1f)]
        [TestCase(-1f, 0f)]
        [TestCase(1f, 1f)]
        public void MovementSpace_PivotFollowsDirection(float x, float z)
        {
            m_Profile.positionType = PositionCurveType.Quadratic;
            m_Profile.pivotSpace = PositionCurveSpace.Movement;
            m_Profile.pivotRelativeToStart = true;
            m_Profile.bezierPivot1 = new Vector3(1f, 2f, 3f);
            var forward = new Vector3(x, 0f, z).normalized;
            var right = Vector3.Cross(Vector3.up, forward);

            var path = m_Profile.GetPath(Vector3.zero, forward * 10f);

            AssertEqual(right + Vector3.up * 2f + forward * 3f, path.Pivot1);
        }

        [Test]
        public void MovementSpace_InPlace_PivotInWorldAxes()
        {
            m_Profile.positionType = PositionCurveType.Quadratic;
            m_Profile.pivotSpace = PositionCurveSpace.Movement;
            m_Profile.bezierPivot1 = new Vector3(0f, 2f, 0f);
            var point = new Vector3(3f, 0f, 1f);

            var path = m_Profile.GetPath(point, point);

            AssertEqual(point + Vector3.up * 2f, path.Pivot1);
            AssertEqual(point + Vector3.up, path.Evaluate(0.5f));
        }

        [Test]
        public void DistanceScale_MovementSpace_ScalesPivot()
        {
            m_Profile.positionType = PositionCurveType.Quadratic;
            m_Profile.pivotSpace = PositionCurveSpace.Movement;
            m_Profile.positionScaleType = PositionCurveScaleType.Distance;
            m_Profile.pivotRelativeToStart = true;
            m_Profile.bezierPivot1 = new Vector3(0f, 0.5f, 0f);

            var path = m_Profile.GetPath(Vector3.zero, new Vector3(0f, 0f, -6f));

            AssertEqual(new Vector3(0f, 3f, 0f), path.Pivot1);
        }

        [Test]
        public void AxisScale_Cubic_UsesOwnAxis()
        {
            m_Profile.positionType = PositionCurveType.Cubic;
            m_Profile.positionScaleType = PositionCurveScaleType.AxisBoth;
            m_Profile.bezierPivot1 = Vector3.one;
            m_Profile.bezierPivot2 = Vector3.one;
            var end = new Vector3(2f, 5f, 0f);

            var path = m_Profile.GetPath(Vector3.zero, end);

            AssertEqual(new Vector3(2f, 5f, 1f), path.Pivot1);
            AssertEqual(end + new Vector3(2f, 5f, 1f), path.Pivot2);
        }

        private static void AssertEqual(Vector3 expected, Vector3 actual)
        {
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(0.0001f), $"expected {expected}, actual {actual}");
        }
    }
}
