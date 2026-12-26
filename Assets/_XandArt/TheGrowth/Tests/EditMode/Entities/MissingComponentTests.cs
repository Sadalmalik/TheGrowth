using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Model.Entities;
using UnityEditor;

namespace TheGrowth.Tests.EditMode.Entities
{
    /// <summary>
    /// Компонент пропавшего типа в ассете конфига: номер и тип, запрет правок, которые стёрли бы его данные, сохранность данных
    /// при остальных правках.
    /// </summary>
    public sealed class MissingComponentTests
    {
        // Мозг, пропавший тип, счетчик
        private const int MissingIndex = 1;

        private MissingComponentAsset m_Asset;

        [SetUp]
        public void SetUp()
        {
            m_Asset = new MissingComponentAsset();
        }

        [TearDown]
        public void TearDown()
        {
            m_Asset.Dispose();
        }

        [Test]
        public void Find_IndexAndTypeName()
        {
            Assert.That(MissingComponentTool.Find(m_Asset.Model), Is.EqualTo(new[] { MissingIndex }));
            Assert.IsTrue(MissingComponentTool.TryGetType(m_Asset.Model, MissingIndex, out ManagedReferenceMissingType type));
            Assert.AreEqual(MissingComponentAsset.TypeName, MissingComponentTool.GetTypeName(type));
        }

        [Test]
        public void Check_OneErrorAtComponent()
        {
            var errors = EntityModelChecks.Check(m_Asset.Model).Where(problem => !problem.IsWarning).ToList();

            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains($"component type {MissingComponentAsset.TypeName}", errors[0].Message);
            Assert.AreEqual("m_Components.Array.data[1]", errors[0].PropertyPath);
        }

        [Test]
        public void Edits_ThatShiftMissing_AreRefused()
        {
            var model = m_Asset.Model;

            Assert.IsFalse(EntityModelEditing.CanMove(model, 0, 1, out string reason));
            StringAssert.Contains("component 1 (missing type)", reason);
            Assert.IsFalse(EntityModelEditing.Move(model, 2, 1));
            Assert.IsFalse(EntityModelEditing.Move(model, 2, 0));
            EntityModelEditing.SetKind(model, EntityKind.Mechanic);
            Assert.IsFalse(EntityModelEditing.CanRemove(model, 0, out _), "the brain is not required, but stands before");
            Assert.IsTrue(EntityModelEditing.CanRemove(model, 2, out _));
        }

        [Test]
        public void AllowedEdits_KeepData()
        {
            var model = m_Asset.Model;
            EntityModelEditing.Remove(model, 2);
            EntityModelEditing.Add(model, typeof(LinkSettings));
            EntityModelEditing.Add(model, typeof(CounterSettings));
            Assert.IsTrue(EntityModelEditing.Move(model, 3, 2));

            var saved = m_Asset.Save();

            Assert.That(saved, Does.Contain("class: RemovedSettings").And.Contain(MissingComponentAsset.Data));
            Assert.That(
                m_Asset.Model.Components.Select(settings => settings?.GetType()),
                Is.EqualTo(new[] { typeof(CardBrainSettings), null, typeof(CounterSettings), typeof(LinkSettings) }));
            Assert.That(MissingComponentTool.Find(m_Asset.Model), Is.EqualTo(new[] { MissingIndex }));
        }

        [Test]
        public void EditOfNeighbourField_KeepsData()
        {
            using (var serialized = new SerializedObject(m_Asset.Model))
            {
                serialized.FindProperty("m_Components.Array.data[2].Start").intValue = 5;
                serialized.ApplyModifiedProperties();
            }

            Assert.That(m_Asset.Save(), Does.Contain(MissingComponentAsset.Data).And.Contain("Start: 5"));
            Assert.That(MissingComponentTool.Find(m_Asset.Model), Is.EqualTo(new[] { MissingIndex }));
        }

        // В файле после записи на месте пропавшего типа - счетчик: номера в файле и в памяти разные
        [Test]
        public void RemoveMissing_SaveAndUndo_StillKeepsPlaceAndData()
        {
            var model = m_Asset.Model;
            Remove(model);
            AssetDatabase.SaveAssetIfDirty(model);

            Undo.PerformUndo();

            Assert.That(MissingComponentTool.Find(model), Is.EqualTo(new[] { MissingIndex }));
            Assert.IsFalse(EntityModelEditing.CanMove(model, 2, 1, out _));
            Assert.IsFalse(EntityModelEditing.CanRemove(model, 0, out _));
            model.ComponentList[0] = new MarkerSettings();
            Assert.IsEmpty(EntityModelEditing.AddMissingComponents(model), "the brain would be inserted before");
            Assert.That(m_Asset.Save(), Does.Contain(MissingComponentAsset.Data));
        }

        [Test]
        public void RemoveMissing_UndoReturnsData()
        {
            var model = m_Asset.Model;
            Remove(model);
            Assert.IsFalse(EntityModelEditing.HasMissingTypes(model));

            Undo.PerformUndo();

            Assert.IsTrue(EntityModelEditing.HasMissingTypes(model));
            Assert.That(m_Asset.Save(), Does.Contain(MissingComponentAsset.Data));
        }

        private static void Remove(EntityModel model)
        {
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(model, "Remove");
            Assert.IsTrue(EntityModelEditing.Remove(model, MissingIndex));
            EditorUtility.SetDirty(model);
            Undo.FlushUndoRecordObjects();
        }
    }

    // Ассет конфига карты на диске: мозг, компонент пропавшего типа с данными, счетчик
    public sealed class MissingComponentAsset : IDisposable
    {
        public const string TypeName = "TheGrowth.Tests.EditMode.Entities.RemovedSettings";
        public const string Data = "Start: 77";

        private const string Folder = "Assets/__T089MissingTest";
        private const string AssetPath = Folder + "/Missing.asset";

        public EntityModel Model => AssetDatabase.LoadAssetAtPath<EntityModel>(AssetPath);

        public MissingComponentAsset()
        {
            AssetDatabase.DeleteAsset(Folder);
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(Folder));
            var model = EntityModelEditing.CreatePreset(EntityKind.Card);
            model.SetId("Missing");
            model.ComponentList.Add(new MissingSourceSettings { Start = 77 });
            model.ComponentList.Add(new CounterSettings());
            AssetDatabase.CreateAsset(model, AssetPath);
            Reload(File.ReadAllText(AssetPath).Replace("class: MissingSourceSettings", "class: RemovedSettings"));
        }

        // Записать и загрузить заново; возвращает текст ассета
        public string Save()
        {
            EditorUtility.SetDirty(Model);
            AssetDatabase.SaveAssetIfDirty(Model);
            var text = File.ReadAllText(AssetPath);
            Reload(text);
            return text;
        }

        public void Dispose()
        {
            AssetDatabase.DeleteAsset(Folder);
        }

        private static void Reload(string text)
        {
            File.WriteAllText(AssetPath, text);
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
        }
    }

    // Тип, который в ассете подменяется несуществующим
    [Serializable]
    [ComponentKey("test_missing")]
    public sealed class MissingSourceSettings : ComponentSettings<MarkerBehaviour>
    {
        public int Start;
    }
}
