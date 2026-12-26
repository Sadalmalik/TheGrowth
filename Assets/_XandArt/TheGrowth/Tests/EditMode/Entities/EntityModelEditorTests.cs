using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Entities;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Heroes;
using TheGrowth.Presentation.Cards;
using TheGrowth.Tests.EditMode.Controls;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Entities
{
    /// <summary>
    /// Инспектор модели (<see cref="EntityModelEditor"/>) в окне: разделы компонентов и их кнопки, смена вида, Undo, ошибки у
    /// полей и в шапке, пропавший тип, файл скрипта. Теги и переменные - из реестра проекта.
    /// </summary>
    public sealed class EntityModelEditorTests
    {
        private const double Timeout = 5.0;
        private const string TempFolder = "Assets/__T089EditorTest";
        private const string ScriptPath = TempFolder + "/Door" + ScriptSyntax.ScriptExtension;

        private readonly List<Object> m_Objects = new List<Object>();
        private EntityModelEditor m_Editor;
        private EditorWindow m_Window;

        [TearDown]
        public void TearDown()
        {
            if (m_Window != null)
                m_Window.Close();

            if (m_Editor != null)
                Object.DestroyImmediate(m_Editor);

            foreach (var item in m_Objects)
                Object.DestroyImmediate(item);

            m_Objects.Clear();
            AssetDatabase.DeleteAsset(TempFolder);
        }

        private EntityModel CreateModel(EntityKind kind, params ComponentSettings[] components)
        {
            var model = EntityModelEditing.CreatePreset(kind);
            model.SetId("Test");
            model.ComponentList.AddRange(components);
            m_Objects.Add(model);
            return model;
        }

        private static EntityModel CreateAsset(string name, params string[] tags)
        {
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(TempFolder));
            var model = EntityModelEditing.CreatePreset(EntityKind.Card);
            model.TagList.AddRange(tags);
            AssetDatabase.CreateAsset(model, $"{TempFolder}/{name}.asset");
            return model;
        }

        private IEnumerator Open(EntityModel model, float height = 900f)
        {
            m_Editor = (EntityModelEditor)Editor.CreateEditor(model);
            var root = new InspectorElement(m_Editor);
            var scroll = new ScrollView { style = { flexGrow = 1f } };
            scroll.Add(root);
            m_Window = ControlsTestKit.OpenWindow(scroll);
            m_Window.position = new Rect(0f, 0f, 460f, height);
            yield return WaitFor(() => ControlsTestKit.IsLaidOut(root), "the inspector is not laid out");
        }

        // Конфиг со скриптом: файл записан рядом и импортирован
        private static EntityModel CreateScripted(string script)
        {
            var model = CreateAsset("Door");
            File.WriteAllText(ScriptPath, script);
            AssetDatabase.ImportAsset(ScriptPath);
            return model;
        }

        private bool IsVisible(VisualElement element)
        {
            var viewport = m_Window.rootVisualElement.Q<ScrollView>().contentViewport.worldBound;
            return element.worldBound.yMin >= viewport.yMin && element.worldBound.yMax <= viewport.yMax;
        }

        // Раскладка успокоилась: поля компонентов создаются привязкой не сразу и сдвигают скрипт
        private static IEnumerator WaitFrames()
        {
            for (var i = 0; i < 30; i++)
                yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string message)
        {
            var end = EditorApplication.timeSinceStartup + Timeout;
            while (!condition() && EditorApplication.timeSinceStartup < end)
                yield return null;

            Assert.IsTrue(condition(), message);
        }

        private string[] Titles()
        {
            return m_Editor.Components.Select(component => component.Title).ToArray();
        }

        private EntityFieldView GetField(string path)
        {
            return m_Window.rootVisualElement.Q<EntityFieldView>(path);
        }

        private IEnumerator Click(VisualElement element)
        {
            yield return WaitFor(() => ControlsTestKit.IsLaidOut(element), "the element is not laid out");
            ControlsTestKit.Step(() => ControlsTestKit.Click(element));
        }

#region Components

        [UnityTest]
        public IEnumerator Components_TitleKeyButtons()
        {
            yield return Open(CreateModel(EntityKind.Card, new CardTextsSettings("Door", null)));

            Assert.That(Titles(), Is.EqualTo(new[] { "Card Brain", "Card Texts" }));
            var brain = m_Editor.Components[0];
            Assert.AreEqual("card_brain · required", brain.Note);
            Assert.IsFalse(brain.RemoveButton.enabledSelf);
            StringAssert.Contains("required for a card", brain.RemoveButton.tooltip);
            Assert.IsFalse(brain.UpButton.enabledSelf, "first");
            Assert.IsTrue(brain.DownButton.enabledSelf);

            var texts = m_Editor.Components[1];
            Assert.AreEqual("texts", texts.Note);
            Assert.IsTrue(texts.RemoveButton.enabledSelf);
            Assert.IsFalse(texts.DownButton.enabledSelf, "last");
            Assert.AreEqual(2, texts.Fields.Count);
            Assert.AreEqual("Door", texts.Q<TextField>().value);
        }

        [UnityTest]
        public IEnumerator AddMoveRemove_EachIsOneUndoStep()
        {
            yield return Open(CreateModel(EntityKind.Card));

            ControlsTestKit.Step(() => m_Editor.AddComponent(typeof(CardTextsSettings)));
            Assert.That(Titles(), Is.EqualTo(new[] { "Card Brain", "Card Texts" }));
            yield return Click(m_Editor.Components[1].UpButton);
            Assert.That(Titles(), Is.EqualTo(new[] { "Card Texts", "Card Brain" }));
            yield return Click(m_Editor.Components[0].RemoveButton);
            Assert.That(Titles(), Is.EqualTo(new[] { "Card Brain" }));

            Undo.PerformUndo();
            Assert.That(Titles(), Is.EqualTo(new[] { "Card Texts", "Card Brain" }));
            Undo.PerformUndo();
            Assert.That(Titles(), Is.EqualTo(new[] { "Card Brain", "Card Texts" }));
            Undo.PerformUndo();
            Assert.That(Titles(), Is.EqualTo(new[] { "Card Brain" }));
        }

        [UnityTest]
        public IEnumerator KindChange_AddsRequired_OneUndoStep()
        {
            var model = CreateModel(EntityKind.Modifier);
            yield return Open(model);

            ControlsTestKit.Step(() => m_Editor.Box.KindField.value = EntityKind.Card);

            Assert.AreEqual(EntityKind.Card, model.Kind);
            Assert.That(Titles(), Is.EqualTo(new[] { "Card Brain" }));

            Undo.PerformUndo();
            Assert.AreEqual(EntityKind.Modifier, model.Kind);
            Assert.AreEqual(EntityKind.Modifier, m_Editor.Box.KindField.value);
            Assert.IsEmpty(Titles());
        }

        [UnityTest]
        public IEnumerator ChangeOutside_UpdatesSections()
        {
            var model = CreateModel(EntityKind.Card);
            yield return Open(model);

            EntityModelEditing.Add(model, typeof(CardTextsSettings));

            yield return WaitFor(() => m_Editor.Components.Count == 2, "the new component is not shown");
        }

        [Test]
        public void Picker_AddedAndUnusable_AreDisabled()
        {
            var items = ComponentPicker.CreateItems(
                CreateModel(EntityKind.Card),
                new[] { typeof(CardBrainSettings), typeof(CardTextsSettings), typeof(KeylessSettings) });

            Assert.That(items.Select(item => item.Name), Is.EqualTo(new[] { "Card Brain", "Card Texts", "Keyless" }));
            Assert.AreEqual("already added", items[0].DisabledReason);
            Assert.IsTrue(items[1].IsEnabled);
            Assert.AreEqual("texts", items[1].Note);
            StringAssert.Contains("no [ComponentKey]", items[2].DisabledReason);
        }

#endregion


#region Errors

        [UnityTest]
        public IEnumerator Errors_AtFields_CountInHeader()
        {
            var model = CreateModel(EntityKind.Card, new HeroCardSettings(), new CardVisualSettings(null, null, null, "charges"));
            model.TagList.Add("Hero");
            yield return Open(model);

            Assert.AreEqual("● 2 errors", m_Editor.Header.CountText);
            Assert.IsEmpty(m_Editor.Header.ErrorText, "both have fields");
            var character = GetField("m_Components.Array.data[1].m_Character");
            StringAssert.Contains("no character", character.Error);
            Assert.IsTrue(ControlsTestKit.HasError(character));
            StringAssert.Contains("'charges'", GetField("m_Components.Array.data[2].m_NumberVariable").Error);
            Assert.IsNull(GetField("m_Components.Array.data[2].m_Frame").Error);
            Assert.IsNull(m_Editor.Components[1].Error, "shown at the field");
            Assert.IsTrue(ControlsTestKit.HasError(m_Editor.Components[1].Q<SectionBox>()), "seen when collapsed");
            Assert.IsFalse(ControlsTestKit.HasError(m_Editor.Components[0].Q<SectionBox>()));

            model.VariableList.Add(new EntityVariable("charges"));
            yield return WaitFor(() => m_Editor.Header.CountText == "● 1 error", "the fixed error is still shown");
        }

        [UnityTest]
        public IEnumerator EmptyId_ErrorAtField()
        {
            var model = CreateModel(EntityKind.Card);
            model.SetId(string.Empty);
            yield return Open(model);

            StringAssert.Contains("empty id", GetField("m_Id").Error);
            model.SetId("Old Door");
            m_Editor.Refresh();
            StringAssert.Contains("is not an identifier", GetField("m_Id").Error);
            Assert.AreEqual("● 1 error", m_Editor.Header.CountText);
        }

        [UnityTest]
        public IEnumerator WrongModelKind_ErrorAtField()
        {
            var linked = CreateModel(EntityKind.Card);
            yield return Open(CreateModel(EntityKind.Card, new LinkSettings { Modifier = linked }));

            var field = GetField("m_Components.Array.data[1].Modifier");
            StringAssert.Contains("is a card, expected modifier", field.Error);
            Assert.IsTrue(ControlsTestKit.HasError(field));
        }

        [UnityTest]
        public IEnumerator ErrorOfComponent_InItsSection_ErrorWithoutField_InHeader()
        {
            var model = CreateModel(EntityKind.Mechanic, new HeroCardSettings(), null);
            model.SetKind(EntityKind.Card);
            model.ComponentList[0] = new KeylessSettings();
            yield return Open(model);

            StringAssert.Contains("no [ComponentKey]", m_Editor.Components[0].Error);
            Assert.AreEqual("Empty component", m_Editor.Components[1].Title);
            StringAssert.Contains("required component Card Brain", m_Editor.Header.ErrorText);
            Assert.AreEqual("● 3 errors", m_Editor.Header.CountText);
        }

        [UnityTest]
        public IEnumerator NoErrors_HeaderIsHidden()
        {
            yield return Open(CreateModel(EntityKind.Card));

            Assert.IsTrue(m_Editor.Header.ClassListContains("growth-hidden"));
        }

        [UnityTest]
        public IEnumerator MissingType_Stub_NeighboursKeepPlaces()
        {
            using var asset = new MissingComponentAsset();
            yield return Open(asset.Model);

            var stub = m_Editor.Components[1];
            Assert.AreEqual("Missing type", stub.Title);
            Assert.AreEqual(MissingComponentAsset.TypeName, stub.Note);
            StringAssert.Contains("[MovedFrom]", stub.Error);
            Assert.IsNull(stub.UpButton);
            Assert.IsTrue(stub.RemoveButton.enabledSelf);
            Assert.IsFalse(m_Editor.Components[0].DownButton.enabledSelf);
            StringAssert.Contains("data would be lost", m_Editor.Components[2].UpButton.tooltip);

            ControlsTestKit.Step(() => m_Editor.AddComponent(typeof(CardTextsSettings)));
            Assert.That(asset.Save(), Does.Contain(MissingComponentAsset.Data));
            m_Window.Close();
        }

#endregion


#region Script and preview

        [UnityTest]
        public IEnumerator Script_CreatedNextToAsset()
        {
            yield return Open(CreateAsset("Door"));
            Assert.IsNull(m_Editor.Script, "no file, no script");

            yield return Click(m_Editor.Box.CreateScriptButton);

            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<TextAsset>(ScriptPath));
            Assert.IsNull(m_Editor.Box.CreateScriptButton);
            Assert.IsNull(m_Editor.Script.View.Document.Blocker);
            Assert.IsNotNull(m_Editor.Script.Q(className: "script-view__empty"));
            Assert.AreEqual("empty — below", m_Editor.Box.ScriptSummary);
        }

        [UnityTest]
        public IEnumerator Script_Summary_FollowsFile()
        {
            yield return Open(CreateScripted(
                "AllowedMoves -> [free slots]\n\nOnPlaced:\n    end turn\n\nOnStep:\n    end turn\n"));
            Assert.AreEqual("2 hooks, 1 property — below", m_Editor.Box.ScriptSummary);

            File.WriteAllText(ScriptPath, "OnPlaced:\n    call Spend\n\nSpend:\n    end turn\n");

            yield return WaitFor(
                () => m_Editor.Box.ScriptSummary == "1 hook, 1 other section — below",
                "the summary is not updated");
        }

        [UnityTest]
        public IEnumerator Script_Summary_SceneObject_CountsHooksAndEvents()
        {
            var model = CreateScripted(
                "OnClicked:\n    end turn\n\nOnHubEntered:\n    end turn\n\nOnPlaced:\n    end turn\n\nOnStep:\n    end turn\n");
            model.SetKind(EntityKind.SceneObject);

            yield return Open(model);

            Assert.AreEqual("1 hook, 1 event, 2 other sections — below", m_Editor.Box.ScriptSummary);
        }

        [UnityTest]
        public IEnumerator Script_Summary_FollowsKind()
        {
            yield return Open(CreateScripted("OnHubEntered:\n    end turn\n\nOnPlaced:\n    end turn\n\nOnStep:\n    end turn\n"));
            Assert.AreEqual("2 hooks, 1 other section — below", m_Editor.Box.ScriptSummary);

            ControlsTestKit.Step(() => m_Editor.Box.KindField.value = EntityKind.SceneObject);
            Assert.AreEqual("1 event, 2 other sections — below", m_Editor.Box.ScriptSummary);

            Undo.PerformUndo();
            Assert.AreEqual("2 hooks, 1 other section — below", m_Editor.Box.ScriptSummary);
        }

        [UnityTest]
        public IEnumerator Script_EditAndUndoOfModel_KeepView()
        {
            yield return Open(CreateScripted("OnPlaced:\n    end turn\n"));
            var script = m_Editor.Script;
            var document = script.View.Document;

            ControlsTestKit.Step(() => m_Editor.AddComponent(typeof(CardTextsSettings)));
            Assert.AreEqual(2, m_Editor.Components.Count);
            Undo.PerformUndo();

            Assert.AreEqual(1, m_Editor.Components.Count);
            Assert.AreSame(script, m_Editor.Script);
            Assert.AreSame(document, m_Editor.Script.View.Document);
            Assert.IsNotNull(script.panel);
        }

        [UnityTest]
        public IEnumerator Script_DeletedAndRenamedFile()
        {
            yield return Open(CreateScripted("OnPlaced:\n    end turn\n"));

            Assert.IsEmpty(AssetDatabase.RenameAsset(ScriptPath, "Other"));
            yield return WaitFor(() => m_Editor.Script == null, "the script of another name is shown");
            Assert.IsNotNull(m_Editor.Box.CreateScriptButton);

            Assert.IsEmpty(AssetDatabase.RenameAsset(TempFolder + "/Other" + ScriptSyntax.ScriptExtension, "Door"));
            yield return WaitFor(() => m_Editor.Script != null, "the renamed script is not shown");

            Assert.IsTrue(AssetDatabase.DeleteAsset(ScriptPath));
            yield return WaitFor(() => m_Editor.Script == null, "the deleted script is shown");
            Assert.IsTrue(m_Editor.Box.CreateScriptButton.enabledSelf);
        }

        [UnityTest]
        public IEnumerator Script_ScrollToSectionAndError_InsideInspector()
        {
            var sections = Enumerable.Range(0, 60).Select(i => $"S{i}:\n    {(i == 5 ? "flip []" : "end turn")}\n");
            LogAssert.Expect(LogType.Error, new Regex(@"parameter \[Card\] is not set"));
            var model = CreateScripted(string.Join("\n", sections));
            model.ComponentList.Add(new CardVisualSettings(null, null, null));
            var state = new ScriptViewState("Door") { TargetSection = "S50" };

            yield return Open(model, height: 400f);
            yield return WaitFrames();

            Assert.IsNull(state.TargetSection);
            var section = m_Editor.Script.View.Sections[50];
            Assert.IsTrue(IsVisible(section.Header), $"{section.Header.worldBound}");

            m_Editor.Script.View.GoToFirstError();
            yield return WaitFrames();

            var error = m_Editor.Script.View.Document.FindFirstError();
            var row = m_Editor.Script.View.Query<ScriptBlockView>().Where(view => view.Block == error.Block).First();
            Assert.IsTrue(IsVisible(row.Head), $"{row.Head.worldBound}");
        }

        [UnityTest]
        public IEnumerator Script_SameFileInTwoInspectors()
        {
            yield return Open(CreateScripted("OnPlaced:\n    end turn\n    autosave\n"));
            var other = new ScriptFileView(ScriptPath);
            m_Window.rootVisualElement.Add(other);
            other.View.Select(other.View.Document.GetBlocks().Last());

            File.WriteAllText(ScriptPath, "OnPlaced:\n    end turn\n    end turn\n    autosave\n");

            yield return WaitFor(
                () => new[] { other, m_Editor.Script }.All(file => file.View.Document.GetBlocks().Count() == 3),
                "both editors show the file");
            Assert.AreEqual("autosave", m_Editor.Script.View.Selected.Text, "the selection is shared");
            Assert.AreEqual("autosave", other.View.Selected.Text);
        }

        [UnityTest]
        public IEnumerator Script_CannotBeCreated_ReasonInTooltip()
        {
            yield return Open(CreateAsset("Old Door"));

            Assert.IsFalse(m_Editor.Box.CreateScriptButton.enabledSelf);
            StringAssert.Contains("'Old Door' is not an identifier", m_Editor.Box.CreateScriptButton.tooltip);
            StringAssert.Contains("asset file", EntityScriptTool.GetCreateBlocker(CreateModel(EntityKind.Card)));
        }

        [Test]
        public void Script_FileNotImported_IsKept()
        {
            var model = CreateAsset("Door");
            const string text = "OnPlaced:\n    autosave\n";
            File.WriteAllText(ScriptPath, text);
            Assert.IsNull(EntityScriptTool.Find(model), "not imported yet");

            Assert.AreEqual(ScriptPath, EntityScriptTool.Create(model));

            Assert.AreEqual(text, File.ReadAllText(ScriptPath));
            Assert.AreEqual(ScriptPath, EntityScriptTool.Find(model));
        }

        [UnityTest]
        public IEnumerator Refresh_KeepsCreateButtonAndChips()
        {
            yield return Open(CreateAsset("Door", "Hero"));
            var button = m_Editor.Box.CreateScriptButton;
            var chip = m_Editor.Box.Q<TagChip>();

            m_Editor.Refresh();

            Assert.AreSame(button, m_Editor.Box.CreateScriptButton);
            Assert.AreSame(chip, m_Editor.Box.Q<TagChip>());
        }

        [UnityTest]
        public IEnumerator Preview_LayersOfVisual()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
            m_Objects.Add(sprite);
            var model = CreateModel(EntityKind.Card, new CardVisualSettings(null, sprite, sprite));
            yield return Open(model);
            Assert.AreEqual(2, m_Editor.Box.Preview.LayerCount);

            ControlsTestKit.Step(() => EditorControlTool.Edit(
                m_Editor.serializedObject.FindProperty("m_Components.Array.data[1].m_Frame"),
                "Clear Frame",
                frame => frame.objectReferenceValue = null));

            yield return WaitFor(() => m_Editor.Box.Preview.LayerCount == 1, "the preview is not updated");
        }

#endregion
    }
}
