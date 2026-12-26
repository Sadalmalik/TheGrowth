using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Entities;
using TheGrowth.EditorTools.SceneObjects;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.Locations;
using TheGrowth.Model.SceneObjects;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using TheGrowth.Presentation.SpineModels;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Presentation;
using TheGrowth.Tests.EditMode.Scripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.SceneObjects
{
    /// <summary>
    /// Вьюхи объекта сцены в локации: состояние сущности при входе, места, анимации Spine сразу в нескольких вьюхах,
    /// проверки вьюх сцены в валидаторе.
    /// </summary>
    public sealed class SceneObjectViewTests
    {
        private const string TempFolder = "Assets/SceneObjectViewTestsTemp";

        private CardTestKit m_Kit;
        private SpineTestKit m_Spine;
        private EntityModel m_Stella;
        private CardSession m_Cards;
        private LocationTestScene m_Scene;
        private SceneObjectView m_Garage;
        private SceneObjectView m_Hall;

        private SceneObject Stella => m_Cards.Session.Get<SceneObjectSystem>().Find(m_Stella).GetRequired<SceneObject>();

        [SetUp]
        public void SetUp()
        {
            m_Spine = new SpineTestKit();
            m_Kit = new CardTestKit();
            LocationTestScene.AddConfig(m_Kit);
            m_Stella = m_Kit.SceneObjectModel(
                "Stella",
                "OnTurnSkipped:\n    spine play \"Action_1\" in [active object]\n    trace [active object] next\n");
            m_Kit.SceneObjectModel("Zoe", "OnTurnSkipped:\n    trace [active object] hello\n");
            m_Cards = new CardSession(m_Kit);
        }

        [TearDown]
        public void TearDown()
        {
            m_Scene?.Dispose();
            m_Scene = null;
            m_Cards.Dispose();
            m_Kit.Dispose();
            m_Spine.Dispose();
            AssetDatabase.DeleteAsset(TempFolder);
        }

#region Helpers

        // Вход в локацию, в которой Stella стоит в Garage и в Hall
        private void Enter()
        {
            m_Scene = new LocationTestScene(m_Cards, AddViews);
        }

        private void AddViews(Transform root)
        {
            m_Garage = AddView(root, "Garage", hasSpine: true);
            m_Hall = AddView(root, "Hall", hasSpine: true);
        }

        private SceneObjectView AddView(Transform root, string place, bool hasSpine, EntityModel model = null)
        {
            var view = new GameObject(place).AddComponent<SceneObjectView>();
            view.transform.SetParent(root, worldPositionStays: false);
            var spine = hasSpine ? Object.Instantiate(m_Spine.Prefab.Spine, view.transform) : null;
            view.Set(model != null ? model : m_Stella, place, spine);
            return view;
        }

        private static SpineAnimator Spine(SceneObjectView view)
        {
            return view.GetComponentInChildren<SpineAnimator>(includeInactive: true);
        }

        private static string Current(SceneObjectView view)
        {
            return SpineTestKit.Current(Spine(view));
        }

        private Probe Run(params string[] lines)
        {
            return Probe.Watch(m_Cards.Runner.Run(m_Cards.Parse(lines), "Start"));
        }

        private void AssertShown(bool garage, bool hall)
        {
            Assert.AreEqual(garage, m_Garage.gameObject.activeSelf, "Garage");
            Assert.AreEqual(hall, m_Hall.gameObject.activeSelf, "Hall");
        }

#endregion


#region Places

        [Test]
        public void Place_ShowsViewOfPlace()
        {
            Enter();
            AssertShown(garage: true, hall: true);

            m_Cards.Run(null, "place [object Stella] in \"Garage\"");
            AssertShown(garage: true, hall: false);

            m_Cards.Run(null, "place [object Stella] in \"Hall\"");
            AssertShown(garage: false, hall: true);
            Assert.AreEqual("Idle*", Current(m_Hall));

            // Вьюхи этого места в сцене нет - не ошибка
            m_Cards.Run(null, "place [object Stella] in \"Roof\"");
            AssertShown(garage: false, hall: false);

            m_Cards.Run(null, "place [object Stella] in \"\"");
            AssertShown(garage: true, hall: true);
        }

        [Test]
        public void Enter_ShowsStateOfEntity_AlsoAfterReload()
        {
            m_Cards.Run(null, "place [object Stella] in \"Hall\"", "spine set \"Idle_2\" in [object Stella]");
            var loaded = m_Kit.Reload(m_Cards.Session);
            m_Cards.Dispose();
            m_Cards = new CardSession(m_Kit, loaded);

            Enter();

            AssertShown(garage: false, hall: true);
            Assert.AreEqual("Idle_2*", Current(m_Hall));
        }

        [Test]
        public void Leave_Detached_NextSceneWorks()
        {
            Enter();
            m_Scene.Dispose();

            m_Cards.Run(null, "place [object Stella] in \"Garage\"", "spine play \"Action_1\" in [object Stella]");
            Enter();

            AssertShown(garage: true, hall: false);
        }

        [Test]
        public void View_WithoutConfig_Error()
        {
            LogAssert.Expect(LogType.Error, new Regex("'Card' has no scene object config"));

            m_Scene = new LocationTestScene(m_Cards, root => AddView(root, "Card", hasSpine: false, m_Kit.Plain));
        }

#endregion


#region Spine

        [Test]
        public void Play_WaitsForAllShownViews()
        {
            Enter();

            var run = Run("spine play \"Action_1\" in [object Stella]");
            Assert.AreEqual("Action_1", Current(m_Garage));
            Assert.AreEqual("Action_1", Current(m_Hall));

            SpineTestKit.Advance(Spine(m_Garage), 1.1f);
            Assert.IsFalse(run.IsCompleted, "Hall is still playing");

            SpineTestKit.Advance(Spine(m_Hall), 1.1f);
            Assert.IsTrue(run.IsCompleted);
            Assert.IsNull(run.Exception, run.Exception?.ToString());
        }

        [Test]
        public void Play_HiddenView_NotWaited()
        {
            Enter();
            m_Cards.Run(null, "place [object Stella] in \"Garage\"");

            var run = Run("spine play \"Action_1\" in [object Stella]");
            SpineTestKit.Advance(Spine(m_Garage), 1.1f);

            Assert.IsTrue(run.IsCompleted);
        }

        // Вьюху скрыли во время анимации - скрипт не должен ждать вечно
        [Test]
        public void Play_ViewHidden_Completed()
        {
            Enter();
            m_Cards.Run(null, "place [object Stella] in \"Garage\"");
            var run = Run("spine play \"Action_1\" in [object Stella]");
            Assert.IsFalse(run.IsCompleted);

            m_Cards.Run(null, "place [object Stella] in \"Hall\"");

            Assert.IsTrue(run.IsCompleted);
            Assert.IsNull(run.Exception, run.Exception?.ToString());
        }

        // Скрытие вьюхи сразу продолжает скрипт: вьюха нового места, вторая в иерархии, к этому моменту уже видна
        [Test]
        public void PlayInBackground_PlaceChanged_NextPlaysInNewPlace()
        {
            Enter();
            m_Cards.Run(null, "place [object Stella] in \"Garage\"");
            Run(
                "background",
                "    spine play \"Action_1\" in [object Stella]",
                "    spine play \"Action_2\" in [object Stella]");
            Assert.AreEqual("Action_1", Current(m_Garage));

            m_Cards.Run(null, "place [object Stella] in \"Hall\"");

            AssertShown(garage: false, hall: true);
            Assert.AreEqual("Action_2", Current(m_Hall));
            Assert.AreEqual(1, m_Cards.Runner.ActiveCount);

            SpineTestKit.Advance(Spine(m_Hall), 1.1f);
            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
            Assert.AreEqual("Idle*", Current(m_Hall));
        }

        [Test]
        public void Play_UnknownAnimation_WarningOnlyWhenShown()
        {
            Enter();

            LogAssert.Expect(LogType.Warning, new Regex("has no animation 'Wave'"));
            m_Cards.Run(null, "spine play \"Wave\" in [object Stella]");

            m_Cards.Run(null, "place [object Stella] in \"Roof\"", "spine play \"Wave\" in [object Stella]");
        }

        [Test]
        public void Play_Picture_NoAnimation()
        {
            m_Scene = new LocationTestScene(m_Cards, root => m_Garage = AddView(root, "Garage", hasSpine: false));

            LogAssert.Expect(LogType.Warning, new Regex("has no animation 'Action_1'"));
            m_Cards.Run(null, "spine play \"Action_1\" in [object Stella]");
        }

        [Test]
        public void Play_LocationClosed_ScriptIsCancelled()
        {
            Enter();
            var run = Run("spine play \"Action_1\" in [object Stella]", "place [object Stella] in \"Hall\"");
            Assert.IsFalse(run.IsCompleted);

            m_Scene.Scope.Dispose();

            Assert.IsTrue(run.IsCompleted);
            Assert.IsNull(Stella.Place);
        }

        // Скрипт Stella ждет анимацию, скрипт Zoe - следующий
        [Test]
        public void GameEvent_LocationClosed_NextObjectNotRun()
        {
            Enter();
            var run = Probe.Watch(m_Cards.Session.Get<GameEventSystem>().Invoke(GameEvents.OnTurnSkipped));
            Assert.IsFalse(run.IsCompleted);

            m_Scene.Scope.Dispose();

            Assert.IsTrue(run.IsCompleted);
            Assert.IsNull(run.Exception, run.Exception?.ToString());
            Assert.IsEmpty(m_Cards.Trace.Entries);
            Assert.AreEqual(0, m_Cards.Runner.ActiveCount);
        }

        [Test]
        public void Set_ChangesIdleOfAllViews()
        {
            Enter();

            m_Cards.Run(null, "spine set \"Idle_2\" in [object Stella]");

            Assert.AreEqual("Idle_2*", Current(m_Garage));
            Assert.AreEqual("Idle_2*", Current(m_Hall));
        }

#endregion


#region Checks

        [Test]
        public void Checks_ConfigKindAndPlace()
        {
            var root = new GameObject("Root", typeof(LocationRoot));
            var outside = new GameObject("Outside");
            try
            {
                var first = AddView(root.transform, "Garage", hasSpine: false);
                var second = AddView(root.transform, "Hall", hasSpine: false);
                Assert.IsEmpty(SceneObjectViewChecks.Check(new[] { first, second }));

                var same = AddView(root.transform, "Garage", hasSpine: false);
                var card = AddView(root.transform, "Card", hasSpine: false, m_Kit.Plain);
                var empty = AddView(root.transform, "Empty", hasSpine: false);
                empty.Set(null, "Empty", null);

                var errors = SceneObjectViewChecks.Check(new[] { first, same, card, empty });

                Assert.AreEqual(3, errors.Count, string.Join("\n", errors));
                StringAssert.Contains("in the same place 'Garage'", errors[0]);
                StringAssert.Contains("scene object view 'Card'", errors[1]);
                StringAssert.Contains("scene object view 'Empty' has no config", errors[2]);

                var lost = AddView(outside.transform, "Lost", hasSpine: false);
                Assert.That(
                    SceneObjectViewChecks.Check(new[] { lost }),
                    Is.EqualTo(new[] { "scene object view 'Lost' is not under a LocationRoot" }));
            }
            finally
            {
                Object.DestroyImmediate(outside);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Checks_Hover()
        {
            var root = new GameObject("Root", typeof(LocationRoot));
            try
            {
                var view = AddView(root.transform, "Door", hasSpine: false);
                var picture = view.gameObject.AddComponent<PictureHover>();
                view.Set(picture);
                AssertError("no collider");

                view.gameObject.AddComponent<BoxCollider>();
                AssertError("without a node");

                var node = new GameObject("Node").transform;
                node.SetParent(view.transform);
                picture.Set(node, Vector3.zero, Vector3.zero, null, null);
                Assert.IsEmpty(SceneObjectViewChecks.Check(new[] { view }));

                node.localScale = Vector3.one * 2f;
                AssertError("hover node with scale");

                node.localScale = Vector3.one;
                var inner = new GameObject("Picture", typeof(BoxCollider));
                inner.transform.SetParent(node);
                AssertError("collider under the hover node");

                void AssertError(string message)
                {
                    StringAssert.Contains(message, SceneObjectViewChecks.Check(new[] { view }).Single());
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Checks_SpineWithSelect_NeedsCollider()
        {
            var root = new GameObject("Root", typeof(LocationRoot));
            try
            {
                var view = AddView(root.transform, "Stella", hasSpine: true);
                StringAssert.Contains("no collider", SceneObjectViewChecks.Check(new[] { view }).Single());
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Место сверяется с вьюхами этого объекта; объект задан не конфигом - с вьюхами всех; пустое место - все вьюхи
        [Test]
        public void UnknownPlacesInScripts_Found()
        {
            var zoe = m_Kit.Registry.GetAll<EntityModel>().Single(model => model.Id == "Zoe");
            var places = new HashSet<(EntityModel, string)> { (m_Stella, "Garage"), (zoe, "Hall") };
            var file = m_Cards.Parse(
                "place [object Stella] in \"Garage\"",
                "place [object Stella] in \"\"",
                "place [active object] in \"Hall\"",
                "background",
                "    place [object Stella] in \"Hall\"",
                "place [active object] in \"Garag\"");

            var unknown = ContentValidator.FindUnknownPlaces(file, CardTestKit.Language, places);

            Assert.That(unknown.Select(command => command.Location.Line), Is.EqualTo(new[] { 6, 7 }));
        }

        [Test]
        public void ValidateProject_ChecksLocationScenes()
        {
            var registry = CreateLocation();
            SaveScene("OtherScene");

            AssertGarageError(ContentValidator.ValidateProject(registry, TempFolder));
        }

        [Test]
        public void ValidateProject_OnClickedWithoutCollider()
        {
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(TempFolder));
            File.WriteAllText($"{TempFolder}/Door.script", "OnClicked:\n    autosave\n");
            var door = EntityModelEditing.CreatePreset(EntityKind.SceneObject);
            AssetDatabase.CreateAsset(door, $"{TempFolder}/Door.asset");
            AssetDatabase.ImportAsset($"{TempFolder}/Door.script");

            var error = ContentValidator.ValidateProject(CreateLocation(door), TempFolder).Single();

            Assert.AreEqual(ContentErrorKind.InvalidSceneObject, error.Kind);
            Assert.AreEqual($"{TempFolder}/GarageScene.unity", error.Path);
            StringAssert.Contains("'Stella' has OnClicked in its script, but no collider", error.Message);
        }

        // script null - модель без скрипта
        [TestCase(null, false)]
        [TestCase("OnStart:\n    autosave\n", false)]
        [TestCase("OnClicked:\n    autosave\n", true)]
        public void ValidateProject_ExitNeedsOnClicked(string script, bool isValid)
        {
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(TempFolder));
            if (script != null)
                File.WriteAllText($"{TempFolder}/Door.script", script);

            var door = EntityModelEditing.CreatePreset(EntityKind.SceneObject);
            AssetDatabase.CreateAsset(door, $"{TempFolder}/Door.asset");
            if (script != null)
                AssetDatabase.ImportAsset($"{TempFolder}/Door.script");

            var errors = ContentValidator.ValidateProject(CreateLocation(door, isExit: true), TempFolder);

            var exitErrors = errors.Where(error => error.Message.Contains("area exit 'Stella' has no OnClicked")).ToList();
            Assert.AreEqual(isValid ? 0 : 1, exitErrors.Count, string.Join("\n", errors));
            Assert.IsTrue(exitErrors.All(error => error.Kind == ContentErrorKind.InvalidSceneObject));
            Assert.IsTrue(exitErrors.All(error => error.Path == $"{TempFolder}/GarageScene.unity"));
        }

        // Проверяется файл на диске, несохраненные правки открытой сцены остаются
        [Test]
        public void ValidateProject_OpenSceneWithChanges_IsKept()
        {
            var registry = CreateLocation();
            var scene = EditorSceneManager.OpenScene($"{TempFolder}/GarageScene.unity", OpenSceneMode.Additive);
            try
            {
                int sceneCount = SceneManager.sceneCount;
                var root = scene.GetRootGameObjects().Single();
                var added = new GameObject("Added");
                added.transform.SetParent(root.transform);
                Object.DestroyImmediate(root.GetComponentInChildren<SceneObjectView>(includeInactive: true).gameObject);
                EditorSceneManager.MarkSceneDirty(scene);

                var errors = ContentValidator.ValidateProject(registry, TempFolder);

                AssertGarageError(errors);
                Assert.IsTrue(scene.isLoaded);
                Assert.IsTrue(scene.isDirty);
                Assert.AreEqual(sceneCount, SceneManager.sceneCount);
                Assert.AreSame(root, scene.GetRootGameObjects().Single());
                Assert.AreSame(added.transform, root.transform.GetChild(0));
                Assert.AreEqual(1, root.transform.childCount, "the deleted view is not restored");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        // Локация со сценой GarageScene, в сцене - вьюха Stella без коллайдера; model null - и без конфига
        private static ContentRegistry CreateLocation(EntityModel model = null, bool isExit = false)
        {
            if (!AssetDatabase.IsValidFolder(TempFolder))
                AssetDatabase.CreateFolder("Assets", Path.GetFileName(TempFolder));

            SaveScene("GarageScene", model, isExit);
            var location = ScriptableObject.CreateInstance<LocationModel>();
            location.SetId("garage");
            using (var serialized = new SerializedObject(location))
            {
                serialized.FindProperty("m_SceneName").stringValue = "GarageScene";
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.CreateAsset(location, $"{TempFolder}/Garage.asset");
            return ContentRegistryBuilder.Rebuild(TempFolder, $"{TempFolder}/Registry.asset");
        }

        private static void AssertGarageError(List<ContentError> errors)
        {
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            Assert.AreEqual(ContentErrorKind.InvalidSceneObject, errors[0].Kind);
            Assert.AreEqual($"{TempFolder}/GarageScene.unity", errors[0].Path);
            StringAssert.Contains("scene object view 'Stella' has no config", errors[0].Message);
        }

        // Файл сцены - содержимое префаба (формат один): сцену в памяти рядом с безымянной сценой тестов не сохранить
        private static void SaveScene(string name, EntityModel model = null, bool isExit = false)
        {
            var root = new GameObject("Root", typeof(LocationRoot));
            var view = new GameObject("Stella").AddComponent<SceneObjectView>();
            view.transform.SetParent(root.transform);
            view.Set(model, null, null);
            view.gameObject.SetActive(false);
            if (isExit)
                root.AddComponent<CameraArea>().SetExit(view);

            var prefabPath = $"{TempFolder}/{name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            File.Copy(prefabPath, $"{TempFolder}/{name}.unity");
            AssetDatabase.DeleteAsset(prefabPath);
            AssetDatabase.ImportAsset($"{TempFolder}/{name}.unity");
        }

#endregion
    }
}
