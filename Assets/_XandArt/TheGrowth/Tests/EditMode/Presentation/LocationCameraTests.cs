using System;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Presentation.Locations;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Presentation
{
    // Камера области: направление от края экрана, скорость, границы, сдвиг пальцем - в лежащей и в стоящей плоскости
    public sealed class LocationCameraTests
    {
        private static readonly Vector2 Screen = new Vector2(1920f, 1080f);
        private static readonly Vector2 Padding = new Vector2(50f, 50f);

        // Поворот области: поле экспедиции и комната, на которую смотрят сбоку
        private const float Lying = 0f;
        private const float Standing = -90f;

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

        // Комната: вправо - X мира, вверх по экрану - Y мира
        [Test]
        public void Move_StandingArea_RightAndUp()
        {
            using var scene = new DragScene(Standing);

            scene.Location.Move(Vector2.right, 0.1f);
            var right = scene.Location.transform.position;
            Assert.Greater(right.x, 0.1f);
            Assert.AreEqual(0f, right.y, 0.0001f);

            scene.Location.Move(Vector2.up, 0.1f);
            scene.Location.Move(Vector2.up, 0.1f);
            Assert.Greater(scene.Location.transform.position.y, 0.1f);
            Assert.AreEqual(0f, scene.Location.transform.position.z, 0.0001f);
            Assert.AreEqual(Quaternion.identity, scene.Location.transform.rotation, "the area does not turn the camera");
        }

        [Test]
        public void Move_BordersFollowArea()
        {
            using var scene = new DragScene(Standing);
            var area = scene.Location.Area;
            area.transform.position = new Vector3(5f, 3f, -2f);
            area.Set("room", new Vector2(1f, 2f), new Vector2(4f, 6f));

            for (var i = 0; i < 1000; i++)
                scene.Location.Move(Vector2.one, 1f / 60f);

            Assert.Less(Vector3.Distance(new Vector3(8f, 8f, -2f), scene.Location.transform.position), 0.001f);
        }

        // Объекты экрана одного размера на экране у камер с разными углами и расстояниями
        [TestCase(24f, 20f)]
        [TestCase(3f, 40f)]
        [TestCase(10f, 65f)]
        public void ScreenScale_SamePartOfScreen(float distance, float fieldOfView)
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            try
            {
                camera.fieldOfView = 20f;
                var expected = camera.WorldToViewportPoint(new Vector3(0f, 1f, 24f));

                camera.fieldOfView = fieldOfView;
                var scale = LocationCamera.GetScreenScale(distance, fieldOfView);
                var actual = camera.WorldToViewportPoint(new Vector3(0f, scale, distance));

                Assert.AreEqual(expected.y, actual.y, 0.0001f);
            }
            finally
            {
                Object.DestroyImmediate(camera.gameObject);
            }
        }

        [Test]
        public void Move_StopsAtBorders_ThenDamps()
        {
            using var scene = new DragScene(Lying);
            var camera = scene.Location;
            for (var i = 0; i < 600; i++)
                camera.Move(Vector2.right, 1f / 60f);

            Assert.AreEqual(12f, camera.transform.position.x, 0.0001f, "the border of the default area 24 x 20");
            Assert.AreEqual(0f, camera.transform.position.z);

            for (var i = 0; i < 60; i++)
                camera.Move(Vector2.left, 1f / 60f);

            Assert.Less(camera.transform.position.x, 12f);
        }

        [Test]
        public void ZeroBorders_CameraStays()
        {
            using var scene = new DragScene(Lying);
            scene.Location.Area.Set(id: null, Vector2.zero, Vector2.zero);

            scene.Location.Drag(new Vector2(600f, 300f), new Vector2(900f, 550f));
            scene.Location.Move(Vector2.right, 1f);

            Assert.AreEqual(Vector3.zero, scene.Location.transform.position);
        }

        [Test]
        public void Drag_FieldPointStaysUnderFinger([Values(Lying, Standing)] float angle)
        {
            using var scene = new DragScene(angle);
            var from = new Vector2(600f, 300f);
            var to = new Vector2(900f, 550f);
            var point = scene.GetFieldPoint(from);

            scene.Location.Drag(from, to);

            var screenPoint = scene.GetScreenPoint(point);
            Assert.Less(Vector2.Distance(to, screenPoint), 0.5f);
            Assert.AreEqual(0f, scene.Location.Area.ToLocal(scene.Location.transform.position).y, 0.001f);
        }

        [Test]
        public void Drag_StopsAtBorders([Values(Lying, Standing)] float angle)
        {
            using var scene = new DragScene(angle);
            for (var i = 0; i < 20; i++)
                scene.Location.Drag(new Vector2(1800f, 1000f), new Vector2(100f, 100f));

            var position = scene.Location.Area.ToLocal(scene.Location.transform.position);
            Assert.AreEqual(12f, position.x, 0.0001f);
            Assert.AreEqual(10f, position.z, 0.0001f);
        }

        [Test]
        public void Drag_NoInertia()
        {
            using var scene = new DragScene(Lying);
            scene.Location.Move(Vector2.right, 1f / 60f);

            scene.Location.Drag(new Vector2(900f, 500f), new Vector2(950f, 500f));
            var position = scene.Location.transform.position;
            scene.Location.Move(Vector2.zero, 1f / 60f);

            Assert.AreEqual(position, scene.Location.transform.position);
        }

        [Test]
        public void Drag_InputBlocked_CameraStays()
        {
            using var scene = new DragScene(Lying);
            using (scene.Input.Block(this))
                scene.Location.Drag(new Vector2(600f, 300f), new Vector2(900f, 550f));

            Assert.AreEqual(Vector3.zero, scene.Location.transform.position);
        }

        // Наклоненная камера над плоскостью области, повернутой по X; экран 1920 x 1080
        private sealed class DragScene : IDisposable
        {
            private readonly Container m_Container = new Container(null, "Test");
            private readonly RenderTexture m_Texture = new RenderTexture((int)Screen.x, (int)Screen.y, 0);
            private readonly CameraArea m_Area = new GameObject("Area").AddComponent<CameraArea>();
            private readonly Camera m_Camera;

            public LocationCamera Location { get; }

            public InputService Input { get; }

            public DragScene(float angle)
            {
                m_Area.transform.rotation = Quaternion.Euler(angle, 0f, 0f);
                Input = m_Container.Add(new InputService());
                m_Container.Add(new GamepadCursor());
                Location = new GameObject("Location Camera").AddComponent<LocationCamera>();
                m_Container.InjectAt(Location);

                m_Camera = new GameObject("Camera").AddComponent<Camera>();
                m_Camera.targetTexture = m_Texture;
                m_Camera.fieldOfView = 20f;
                m_Camera.transform.SetParent(Location.transform, worldPositionStays: false);
                var pose = m_Area.ToWorld(new Pose(new Vector3(0f, 40f, -5f), Quaternion.Euler(80f, 0f, 0f)));
                m_Camera.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);

                var screen = new GameObject("Screen").transform;
                screen.SetParent(m_Camera.transform, worldPositionStays: false);

                var serialized = new SerializedObject(Location);
                serialized.FindProperty("m_Camera").objectReferenceValue = m_Camera;
                serialized.FindProperty("m_ScreenNode").objectReferenceValue = screen;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Location.Initialize(m_Area);
            }

            public Vector3 GetFieldPoint(Vector2 position)
            {
                var ray = m_Camera.ScreenPointToRay(position);
                new Plane(m_Area.transform.up, m_Area.transform.position).Raycast(ray, out float distance);
                return ray.GetPoint(distance);
            }

            public Vector2 GetScreenPoint(Vector3 point)
            {
                return m_Camera.WorldToScreenPoint(point);
            }

            public void Dispose()
            {
                m_Camera.targetTexture = null;
                Object.DestroyImmediate(Location.gameObject);
                Object.DestroyImmediate(m_Area.gameObject);
                Object.DestroyImmediate(m_Texture);
                m_Container.Dispose();
            }
        }
    }
}
