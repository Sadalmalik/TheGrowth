using NUnit.Framework;
using TheGrowth.Presentation.Locations;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Presentation
{
    // Камера локации: направление от края экрана, скорость, границы
    public sealed class LocationCameraTests
    {
        private static readonly Vector2 Screen = new Vector2(1920f, 1080f);
        private static readonly Vector2 Padding = new Vector2(50f, 50f);

        [TestCase(960f, 540f, 0f, 0f)]
        [TestCase(0f, 540f, -1f, 0f)]
        [TestCase(1920f, 540f, 1f, 0f)]
        [TestCase(1895f, 0f, 0.5f, -1f)]
        [TestCase(960f, 1055f, 0f, 0.5f)]
        [TestCase(-10f, 540f, 0f, 0f)]
        [TestCase(960f, 1200f, 0f, 0f)]
        public void EdgeDirection(float x, float y, float expectedX, float expectedY)
        {
            var direction = LocationCamera.GetEdgeDirection(new Vector2(x, y), Screen, Padding);

            Assert.AreEqual(expectedX, direction.x, 0.0001f);
            Assert.AreEqual(expectedY, direction.y, 0.0001f);
        }

        [Test]
        public void Move_StopsAtBorders_ThenDamps()
        {
            var camera = new GameObject("Camera").AddComponent<LocationCamera>();
            try
            {
                for (var i = 0; i < 600; i++)
                    camera.Move(new Vector2(1f, 0f), 1f / 60f);

                Assert.AreEqual(12f, camera.transform.position.x, 0.0001f, "the border of the default area 24 x 20");
                Assert.AreEqual(0f, camera.transform.position.z);

                for (var i = 0; i < 60; i++)
                    camera.Move(new Vector2(-1f, 0f), 1f / 60f);

                Assert.Less(camera.transform.position.x, 12f);
            }
            finally
            {
                Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
