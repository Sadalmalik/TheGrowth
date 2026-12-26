using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Saves;
using TheGrowth.EditorTools.Content;
using TheGrowth.Model;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Tests.EditMode.Content;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Locations
{
    // Камера и объекты экрана при входе в локацию: префабы по типу, старт из сцены, ошибки конфига и его проверка
    public sealed class LocationViewTests
    {
        private ContentTestKit m_Kit;
        private LocationTestKit m_Objects;
        private LocationViewConfig m_Config;
        private LifetimeScope m_Global;

        // Префаб камеры - из проекта, объекты экрана - в памяти
        private LocationCamera m_Camera;
        private GameObject m_Screen;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new ContentTestKit();
            m_Objects = new LocationTestKit();
            m_Config = LocationTestKit.Views(m_Kit, hasHand: true);
            m_Camera = m_Config.GetEntry(LocationType.Expedition).Camera;
            m_Screen = m_Objects.Object("screen");
            m_Screen.transform.localPosition = new Vector3(0f, -3f, 24f);
        }

        [TearDown]
        public void TearDown()
        {
            m_Global?.Dispose();
            m_Global = null;
            m_Objects.Dispose();
            m_Kit.Dispose();
        }

        // start - позиция области камеры, center - центр ее границ; null - области в сцене нет
        private LocationRoot Enter(LocationType type, Vector3? start = null, Vector2 center = default, bool hasConfig = true)
        {
            var model = LocationTestKit.Location(m_Kit, "place", "Place", type);
            var assets = hasConfig ? new ContentAsset[] { model, m_Config } : new ContentAsset[] { model };
            m_Global = m_Kit.Global(m_Kit.Registry(assets));
            var root = m_Objects.Object("root").AddComponent<LocationRoot>();
            if (start != null)
            {
                var area = m_Objects.Object("area", root.transform).AddComponent<CameraArea>();
                area.transform.position = start.Value;
                area.Set(id: null, center, new Vector2(24f, 20f));
            }

            LocationScope.Create(Session.Create(m_Global, new SaveGame()), model, root.Initialize);
            return root;
        }

        [Test]
        public void Enter_CameraAtStartOfArea_ScreenUnderCamera()
        {
            m_Config.Set(
                new LocationViewEntry(LocationType.Hub, m_Camera),
                new LocationViewEntry(LocationType.Expedition, m_Camera, m_Screen));

            var root = Enter(LocationType.Expedition, new Vector3(3f, 0f, -4f));

            var camera = root.GetComponentsInChildren<LocationCamera>().Single();
            Assert.AreEqual(new Vector3(3f, 0f, -4f), camera.transform.position);
            CollectionAssert.Contains(root.Behaviours, camera, "the root initializes the created camera");
            CollectionAssert.Contains(root.Behaviours, camera.GetComponent<CardPointer>());
            var screen = camera.ScreenNode.Find("screen");
            Assert.IsNotNull(screen, "the screen objects are children of the camera");
            Assert.AreEqual(m_Screen.transform.localPosition, screen.localPosition);
        }

        [Test]
        public void Enter_EntryOfOtherType_NotUsed()
        {
            m_Config.Set(
                new LocationViewEntry(LocationType.Expedition, m_Camera, m_Screen),
                new LocationViewEntry(LocationType.Hub, m_Camera));

            var root = Enter(LocationType.Hub);

            var camera = root.GetComponentsInChildren<LocationCamera>().Single();
            Assert.IsNull(camera.ScreenNode.Find("screen"), "a hub has no screen objects");
            Assert.AreEqual(Vector3.zero, camera.transform.position, "no area in the scene");
        }

        [Test]
        public void Enter_StartOutsideBorders_CameraAtBorder()
        {
            var root = Enter(LocationType.Expedition, new Vector3(100f, 0f, 0f), new Vector2(-20f, 0f));

            var camera = root.GetComponentInChildren<LocationCamera>();
            Assert.AreEqual(new Vector3(92f, 0f, 0f), camera.transform.position);
        }

        [Test]
        public void Enter_ExpeditionWithoutArea_Warning_CameraAtOrigin()
        {
            LogAssert.Expect(LogType.Warning, new Regex("'place' has no CameraArea, add it.*scene 'Place'"));

            var root = Enter(LocationType.Expedition);

            Assert.AreEqual(Vector3.zero, root.GetComponentInChildren<LocationCamera>().transform.position);
        }

        [Test]
        public void Enter_HubWithoutArea_NoWarning()
        {
            Enter(LocationType.Hub);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enter_NoEntry_ErrorNamesConfigAndType()
        {
            m_Config.Set(new LocationViewEntry(LocationType.Expedition, m_Camera));

            var exception = Assert.Throws<InvalidOperationException>(() => Enter(LocationType.Hub));

            Assert.AreEqual("LocationViewConfig 'LocationViewConfig': no camera prefab for Hub locations", exception.Message);
        }

        [Test]
        public void Enter_NoConfig_ErrorNamesConfig()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => Enter(LocationType.Hub, hasConfig: false));

            StringAssert.Contains("No LocationViewConfig", exception.Message);
        }

        [Test]
        public void Validator_ConfigWithAllTypes_NoErrors()
        {
            Assert.IsEmpty(Validate());
        }

        [Test]
        public void Validator_NoCamera_ErrorPerType()
        {
            m_Config.Set(new LocationViewEntry(LocationType.Hub, camera: null));

            var errors = Validate();

            Assert.That(
                errors.Select(error => error.Message),
                Is.EqualTo(new[] { "no camera prefab for Hub locations", "no camera prefab for Expedition locations" }));
            Assert.IsFalse(errors[0].IsWarning);
            Assert.AreSame(m_Config, errors[0].Context);
        }

        [Test]
        public void Validator_ScreenNodeBehindNearPlane_Error()
        {
            var camera = UnityEngine.Object.Instantiate(m_Camera);
            try
            {
                camera.name = "Close";
                camera.Camera.nearClipPlane = 0.5f;
                camera.ScreenNode.localPosition = new Vector3(0f, 0f, 0.25f);
                m_Config.Set(
                    new LocationViewEntry(LocationType.Hub, camera),
                    new LocationViewEntry(LocationType.Expedition, m_Camera, m_Config.GetEntry(LocationType.Expedition).Screen));

                var error = Validate().Single();

                Assert.IsFalse(error.IsWarning);
                StringAssert.Contains("Hub locations: camera prefab 'Close': the screen node is at distance 0.25", error.Message);
                StringAssert.Contains("near clip plane 0.5", error.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camera.gameObject);
            }
        }

        [Test]
        public void Validator_ExpeditionWithoutHand_Warning()
        {
            var hub = new LocationViewEntry(LocationType.Hub, m_Camera);
            m_Config.Set(hub, new LocationViewEntry(LocationType.Expedition, m_Camera));
            AssertHandWarning();

            m_Config.Set(hub, new LocationViewEntry(LocationType.Expedition, m_Camera, m_Screen));
            AssertHandWarning();
        }

        private void AssertHandWarning()
        {
            var errors = Validate();
            Assert.AreEqual(1, errors.Length);
            Assert.IsTrue(errors[0].IsWarning);
            StringAssert.Contains("no SlotView of slot 'exp/hand'", errors[0].Message);
        }

        [Test]
        public void Validator_TwoEntriesOfType_Error()
        {
            m_Config.Set(
                new LocationViewEntry(LocationType.Hub, m_Camera),
                new LocationViewEntry(LocationType.Expedition, m_Camera),
                new LocationViewEntry(LocationType.Expedition, m_Camera, m_Screen));

            var errors = Validate();

            Assert.AreEqual(1, errors.Length);
            Assert.AreEqual("more than one entry for Expedition locations", errors[0].Message);
        }

        [Test]
        public void Validator_NoConfig_ErrorInCompleteContentOnly()
        {
            var errors = Find(ContentValidator.Validate(Array.Empty<ContentAsset>(), null, isComplete: true));

            Assert.AreEqual(1, errors.Length);
            StringAssert.Contains("no LocationViewConfig in the project", errors[0].Message);
            Assert.IsEmpty(Find(ContentValidator.Validate(Array.Empty<ContentAsset>(), null)));
        }

        private ContentError[] Validate()
        {
            return Find(ContentValidator.Validate(new ContentAsset[] { m_Config }, null));
        }

        private static ContentError[] Find(List<ContentError> errors)
        {
            return errors.Where(error => error.Kind == ContentErrorKind.InvalidLocationViewConfig).ToArray();
        }
    }
}
