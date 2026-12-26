using System;
using System.Linq;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Core.Saves;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Locations;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Model;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Locations;
using TheGrowth.Tests.EditMode.Content;
using TheGrowth.Tests.EditMode.Saves;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Locations
{
    /// <summary>
    /// Области локации: состояние и сейв, команда <c>enter area</c> и её ожидание, камеры и объекты экрана при смене, проверки
    /// сцены и скриптов. Затемнение по времени - в PlayMode.
    /// </summary>
    public sealed class LocationAreaTests
    {
        private ContentTestKit m_Kit;
        private LocationTestKit m_Objects;
        private LocationViewConfig m_Config;
        private LocationModel m_Hub;
        private LocationModel m_OtherHub;
        private LifetimeScope m_Global;
        private Session m_Session;

        private LocationSystem Locations => m_Session.Get<LocationSystem>();

        [SetUp]
        public void SetUp()
        {
            m_Kit = new ContentTestKit();
            m_Objects = new LocationTestKit();
            m_Config = LocationTestKit.Views(m_Kit);
            m_Config.SetFade(0f, 0f);
            m_Hub = LocationTestKit.Location(m_Kit, "hub", "Hub");
            m_OtherHub = LocationTestKit.Location(m_Kit, "other", "Other");
            m_Global = m_Kit.Global(m_Kit.Registry(new ContentAsset[] { m_Hub, m_OtherHub, m_Config }));
            m_Session = Session.Create(m_Global, new SaveGame());
        }

        [TearDown]
        public void TearDown()
        {
            m_Global.Dispose();
            m_Objects.Dispose();
            m_Kit.Dispose();
        }

#region Scene

        private LocationRoot CreateRoot(params string[] ids)
        {
            var root = m_Objects.Object("root").AddComponent<LocationRoot>();
            foreach (var id in ids)
                AddArea(root, id);

            return root;
        }

        private CameraArea AddArea(LocationRoot root, string id, LocationCamera camera = null)
        {
            var area = m_Objects.Object($"area {id}", root.transform).AddComponent<CameraArea>();
            area.Set(id, Vector2.zero, Vector2.one * 10f, camera);
            return area;
        }

        private LocationScope Enter(LocationRoot root)
        {
            Locations.Enter(m_Hub);
            return LocationScope.Create(m_Session, m_Hub, root.Initialize);
        }

        [Test]
        public void Enter_FirstAreaIsStart_OneActiveCamera()
        {
            var root = CreateRoot("Room", "Table");

            var areas = Enter(root).Get<LocationAreas>();

            Assert.AreEqual("Room", areas.Current.Id);
            Assert.AreEqual("Room", Locations.Area, "the model knows the start area");
            AssertOneActiveCamera(root, areas);
        }

        private static void AssertOneActiveCamera(LocationRoot root, LocationAreas areas)
        {
            Assert.AreSame(areas.Camera, root.GetComponentsInChildren<LocationCamera>().Single());
            Assert.AreSame(areas.Current, areas.Camera.Area);
        }

        [Test]
        public void EnterArea_ScreenObjectsMoveToNewCamera_OldCameraOff()
        {
            var screen = m_Objects.Object("screen");
            screen.transform.localPosition = new Vector3(1f, -3f, 0f);
            var camera = m_Config.GetEntry(LocationType.Hub).Camera;
            m_Config.Set(new LocationViewEntry(LocationType.Hub, camera, screen));
            var root = CreateRoot("Room", "Table");
            var areas = Enter(root).Get<LocationAreas>();
            var node = areas.Camera.ScreenNode.Find("screen");

            Assert.IsTrue(Complete(Locations.EnterArea("Table")));

            Assert.AreEqual("Table", areas.Current.Id);
            AssertOneActiveCamera(root, areas);
            Assert.AreSame(areas.Camera.ScreenNode, node.parent);
            Assert.AreEqual(screen.transform.localPosition, node.localPosition);
            Assert.AreEqual(Vector3.one, node.localScale);
        }

        // true - ждать не пришлось
        private static bool Complete(UniTask task)
        {
            bool isCompleted = task.Status.IsCompleted();
            task.GetAwaiter().GetResult();
            return isCompleted;
        }

        [Test]
        public void AreaWithOwnCamera_NotFromConfig()
        {
            var prefab = UnityEngine.Object.Instantiate(m_Config.GetEntry(LocationType.Hub).Camera);
            prefab.name = "Own Camera";
            try
            {
                var root = CreateRoot("Room");
                AddArea(root, "Table", prefab);
                var areas = Enter(root).Get<LocationAreas>();
                Assert.AreNotEqual("Own Camera", areas.Camera.name);

                Complete(Locations.EnterArea("Table"));

                Assert.AreEqual("Own Camera", areas.Camera.name);
                Assert.AreNotSame(prefab, areas.Camera);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(prefab.gameObject);
            }
        }

        [Test]
        public void SavedArea_NotInScene_StartWithWarning()
        {
            Locations.Enter(m_Hub);
            Complete(Locations.EnterArea("Removed"));
            LogAssert.Expect(LogType.Warning, new Regex("Area 'Removed' from the save is not in scene 'Hub'.*'Room'"));

            var areas = Enter(CreateRoot("Room", "Table")).Get<LocationAreas>();

            Assert.AreEqual("Room", areas.Current.Id);
            Assert.AreEqual("Room", Locations.Area);
        }

        // Затемнение не кончилось бы само: в EditMode кадров нет
        [Test]
        public void EnterArea_ShownArea_NoFade()
        {
            m_Config.SetFade(1f, 1f);
            var root = CreateRoot("Room", "Table");
            var scope = Enter(root);

            var entering = Locations.EnterArea("Room");

            Assert.AreEqual(UniTaskStatus.Succeeded, entering.Status);
            Assert.IsFalse(scope.Get<InputService>().IsBlocked);
            Assert.IsEmpty(root.GetComponentsInChildren<Canvas>());
        }

        [Test]
        public void EnterArea_InputFreeAfterwards_NoFadeLeft()
        {
            var root = CreateRoot("Room", "Table");
            var scope = Enter(root);

            Complete(Locations.EnterArea("Table"));

            Assert.IsFalse(scope.Get<InputService>().IsBlocked);
            Assert.IsEmpty(root.GetComponentsInChildren<Canvas>());
        }

#endregion


#region State

        [Test]
        public void Save_KeepsArea_SameLocationEntersIt()
        {
            Locations.Enter(m_Hub);
            Complete(Locations.EnterArea("Table"));
            var save = SaveTestKit.Unpack(SaveTestKit.Pack(m_Session.Capture()));
            m_Session.Dispose();
            m_Session = Session.Create(m_Global, save);

            var areas = Enter(CreateRoot("Room", "Table")).Get<LocationAreas>();

            Assert.AreEqual("Table", areas.Current.Id);
            Assert.AreEqual("Table", Locations.Area);
        }

        [Test]
        public void OtherLocation_AreaReset()
        {
            Locations.Enter(m_Hub);
            Complete(Locations.EnterArea("Table"));

            Locations.Enter(m_OtherHub);

            Assert.IsNull(Locations.Area);
        }

#endregion


#region Command

        [Test]
        public void Command_WaitsForTransition()
        {
            var animator = new FakeAnimator("Room", "Table");
            Locations.Attach(animator, "Room");

            var command = Execute("Table");

            Assert.IsFalse(command.Status.IsCompleted());
            Assert.AreEqual("Table", Locations.Area);
            animator.Finish();
            Assert.AreEqual(UniTaskStatus.Succeeded, command.Status);
        }

        // Переход уже начат: вторая команда ждет его конца
        [Test]
        public void Command_SameAreaDuringTransition_Waits()
        {
            var animator = new FakeAnimator("Room", "Table");
            Locations.Attach(animator, "Room");
            var first = Execute("Table");

            var second = Execute("Table");

            Assert.IsFalse(second.Status.IsCompleted());
            animator.Finish();
            Assert.AreEqual(UniTaskStatus.Succeeded, first.Status);
            Assert.AreEqual(UniTaskStatus.Succeeded, second.Status);
        }

        [Test]
        public void Command_UnknownArea_Warning_AreaKept()
        {
            var animator = new FakeAnimator("Room");
            Locations.Attach(animator, "Room");
            LogAssert.Expect(LogType.Warning, new Regex("enter area: the scene has no area 'Attic'"));

            Assert.IsTrue(Execute("Attic").Status.IsCompleted());

            Assert.AreEqual("Room", Locations.Area);
            Assert.AreEqual(0, animator.ShowCount);
        }

        [Test]
        public void Command_LocationClosedDuringTransition_Cancelled()
        {
            var animator = new FakeAnimator("Room", "Table");
            Locations.Attach(animator, "Room");
            var command = Execute("Table");

            Locations.Detach(animator);
            animator.Finish();

            Assert.AreEqual(UniTaskStatus.Canceled, command.Status);
        }

        [Test]
        public void Command_NotAllowedInDialogs()
        {
            const string line = "enter area \"Table\"";
            Assert.IsEmpty(ScriptImportValidator.Validate("Test.script", $"OnStart:\n    {line}\n"));
            Assert.IsNotEmpty(ScriptImportValidator.Validate("Test.dialog", $"Start:\n    {line}\n"));
        }

        private UniTask Execute(string area)
        {
            var command = new EnterAreaCommand { Area = area };
            return command.Execute(m_Session.Scripts.RootContext).Preserve();
        }

#endregion


#region Validation

        [Test]
        public void Check_SeveralAreas_EmptyAndRepeatedIds()
        {
            var root = CreateRoot("Room", "Room", "");

            var errors = CameraAreaChecks.Check(root.GetComponentsInChildren<CameraArea>(), defaultCamera: null);

            Assert.AreEqual(2, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("has no id", errors[0]);
            StringAssert.Contains("area id 'Room' is used by several areas", errors[1]);
        }

        [Test]
        public void Check_SingleArea_IdNotRequired()
        {
            var areas = CreateRoot("").GetComponentsInChildren<CameraArea>();

            Assert.IsEmpty(CameraAreaChecks.Check(areas, defaultCamera: null));
        }

        // Камера сверху годится для лежащей области, для стоящей нужна своя
        [Test]
        public void Check_CameraLooksAlongPlane_Error()
        {
            var top = m_Config.GetEntry(LocationType.Expedition).Camera;
            var side = UnityEngine.Object.Instantiate(top);
            try
            {
                side.Camera.transform.rotation = Quaternion.identity;
                var root = CreateRoot("Table");
                var room = AddArea(root, "Room");
                room.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                var areas = root.GetComponentsInChildren<CameraArea>();

                var error = CameraAreaChecks.Check(areas, top).Single();
                StringAssert.Contains("area 'area Room': camera 'LocationCamera' looks along the plane of the area", error);

                room.Set("Room", Vector2.zero, Vector2.one, side);
                Assert.IsEmpty(CameraAreaChecks.Check(areas, top));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(side.gameObject);
            }
        }

        // В том числе во вложенных блоках
        [Test]
        public void UnknownAreasInScripts_Found()
        {
            const string text = "OnStart:\n    enter area \"Room\"\n    background\n        enter area \"Attic\"\n";
            var language = ScriptImportValidator.GetRegistry(out _);
            var parser = new ScriptParser(language, PermissiveContentResolver.Instance, PermissiveVariableResolver.Instance);
            var result = parser.Parse("Test", ScriptFileKind.Script, text);
            Assert.IsEmpty(result.Errors);

            var unknown = ContentValidator.FindUnknownAreas(result.File, language, new[] { "Room" }).Single();

            Assert.AreEqual("Attic", unknown.Area);
            Assert.AreEqual(4, unknown.Location.Line);
        }

        [Test]
        public void Project_LocationScenes_NoErrors()
        {
            var report = LocationSceneChecks.CheckScene("TestHub");
            Assert.IsNotEmpty(report.Areas);
            Assert.IsNotEmpty(report.StartLocations);

            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
            var errors = ContentValidator.ValidateProject(registry).Where(
                error => error.Kind is ContentErrorKind.InvalidArea
                    or ContentErrorKind.InvalidSceneObject
                    or ContentErrorKind.InvalidScript);
            Assert.IsEmpty(errors);
        }

#endregion

        // Все ожидания заканчиваются в Finish
        private sealed class FakeAnimator : IAreaAnimator
        {
            private readonly string[] m_Areas;
            private readonly UniTaskCompletionSource m_Transition = new UniTaskCompletionSource();

            public int ShowCount { get; private set; }

            public FakeAnimator(params string[] areas)
            {
                m_Areas = areas;
            }

            public bool HasArea(string areaId)
            {
                return Array.IndexOf(m_Areas, areaId) >= 0;
            }

            public UniTask ShowArea()
            {
                ShowCount++;
                return m_Transition.Task;
            }

            public void Finish()
            {
                m_Transition.TrySetResult();
            }
        }
    }
}
