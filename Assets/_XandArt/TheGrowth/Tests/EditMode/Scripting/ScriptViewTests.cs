using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Tests.EditMode.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Редактор скрипта (ScriptView, ScriptFileView): свертка, выбор, подсветка, переходы, файл изменен снаружи
    public sealed class ScriptViewTests
    {
        private const string HoveredClass = "script-block--hovered";
        private const string SelectedClass = "script-block--selected";
        private const string Text =
            "Spend:\n    end turn\n    /// Charges\n    if [chance 50%]\n        call Next\n    else\n        call Cards.HeroStep\n\n" +
            "/// Second\nNext:\n    reveal [active card]\n    move [] to [hand]\n";

        // Состояние живет до закрытия Unity: у каждого теста свой файл
        private string m_FileId;
        private string m_Path;

        [SetUp]
        public void SetUp()
        {
            m_FileId = $"Test_{Guid.NewGuid():N}";
            m_Path = $"Temp/{m_FileId}{ScriptSyntax.ScriptExtension}";
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(m_Path);
        }

        private ScriptView Show(string text)
        {
            var view = new ScriptView();
            view.Show(ScriptViewTestKit.Create(text, m_FileId), ScriptViewTestKit.Language.Tags);
            return view;
        }

        private static ScriptBlockView FindBlock(VisualElement view, string text)
        {
            return view.Query<ScriptBlockView>().Where(item => item.Block.Text == text).First();
        }

        private static ScriptBlockView FindTitled(VisualElement view)
        {
            return view.Query<ScriptBlockView>().Where(item => item.TitleRow != null).First();
        }

        private static ScriptSegmentView FindSegment(VisualElement view, string text)
        {
            return view.Query<ScriptSegmentView>().Where(item => item.Segment.ToString() == text).First();
        }

        private static string[] GetUnderlined(VisualElement view)
        {
            return view.Query<ScriptSegmentView>(className: "script-segment--underlined")
                .ToList()
                .Select(item => item.Segment.Text)
                .ToArray();
        }

#region Folding

        [Test]
        public void Titled_CollapsedByDefault_StateIsKept()
        {
            var view = Show(Text);
            Assert.IsTrue(view.Sections[0].IsExpanded);
            Assert.IsFalse(view.Sections[1].IsExpanded);
            var block = FindTitled(view);
            Assert.IsFalse(block.IsExpanded);
            Assert.IsEmpty(block.Rows);
            Assert.AreEqual("if · 4 lines", block.TitleRow.Q<Label>(className: "script-row__note").text);

            block.SetExpanded(true);
            view.Sections[1].IsExpanded = true;
            Assert.IsNotEmpty(block.Rows);

            // Строки выше добавлены снаружи: состояние блока и секции то же
            var changed = Show(Text.Replace("    end turn\n", "    end turn\n    // new\n    end turn\n"));
            Assert.IsTrue(FindTitled(changed).IsExpanded);
            Assert.IsTrue(changed.Sections[1].IsExpanded);
        }

        [Test]
        public void DefaultFold_IsNotRemembered()
        {
            const string text = "S:\n    end turn\n";
            Assert.IsTrue(Show(text).Sections[0].IsExpanded);

            Assert.IsFalse(Show($"/// Title\n{text}").Sections[0].IsExpanded);
        }

        [Test]
        public void SameTitles_FoldSeparately()
        {
            var view = Show("S:\n    /// Same\n    end turn\n    /// Same\n    end turn\n");
            var blocks = view.Query<ScriptBlockView>().ToList();

            blocks[1].SetExpanded(true);

            Assert.IsFalse(blocks[0].IsExpanded);
            var again = Show("S:\n    /// Same\n    end turn\n    /// Same\n    end turn\n").Query<ScriptBlockView>().ToList();
            Assert.That(again.Select(item => item.IsExpanded), Is.EqualTo(new[] { false, true }));
        }

#endregion


#region Selection

        [Test]
        public void Selection_FollowsBlock_WhenFileChanges()
        {
            const string text = "S:\n    end turn\n    reveal [hero]\n    flip [hero]\n";
            var view = Show(text);
            view.Select(FindBlock(view, "reveal hero").Block);

            var moved = Show(text.Replace("S:\n", "S:\n    // new\n    // new\n"));
            Assert.AreEqual("reveal hero", moved.Selected.Text);
            Assert.IsTrue(FindBlock(moved, "reveal hero").ClassListContains(SelectedClass));

            // Вторая правка подряд меняет сам блок: он ищется от нового места
            var edited = Show("S:\n    // new\n    // new\n    end turn\n    reveal [active card]\n    flip [hero]\n");
            Assert.AreEqual("reveal active card", edited.Selected.Text);

            edited.Select(null);
            Assert.IsNull(Show(text).Selected);
        }

        [Test]
        public void Selection_LastBlock_StaysLast_WhenBlockAboveRemoved()
        {
            var view = Show("S:\n    end turn\n    flip [hero]\n    end turn\n");
            view.Select(view.Document.GetBlocks().Last());

            var moved = Show("S:\n    end turn\n    end turn\n");

            Assert.AreEqual("S/1", moved.Selected.Path);
        }

        [Test]
        public void Selection_OneBlock()
        {
            var view = Show(Text);
            view.Select(FindBlock(view, "end turn").Block);
            view.Sections[1].IsExpanded = true;

            view.Select(FindBlock(view, "reveal active card").Block);

            Assert.AreEqual(1, view.Query<ScriptBlockView>(className: SelectedClass).ToList().Count);
        }

#endregion


#region Hover

        [Test]
        public void LineId_InTooltip()
        {
            var view = Show("S:\n    end turn #abc123\n    return\n");

            Assert.AreEqual("end turn", FindBlock(view, "end turn").Block.Text);
            StringAssert.Contains("#abc123", FindBlock(view, "end turn").Rows[0].tooltip);
            Assert.That(FindBlock(view, "return").Rows[0].tooltip, Is.Null.Or.Empty);
        }

        [Test]
        public void Hover_InnermostBlock_ElseBelongsToIf()
        {
            var view = Show("S:\n    if [chance 50%]\n        flip [hero]\n    else\n        end turn\n");
            var branch = FindBlock(view, "if chance 50%");

            view.Hover(FindSegment(view, "else"));
            Assert.IsTrue(branch.ClassListContains(HoveredClass));
            Assert.AreSame(branch.Rows[0], branch.Head, "the first line has its own color");

            view.Hover(FindSegment(view, "flip"));
            Assert.IsFalse(branch.ClassListContains(HoveredClass));
            Assert.IsTrue(FindBlock(view, "flip hero").ClassListContains(HoveredClass));

            view.Hover(null);
            Assert.IsEmpty(view.Query<ScriptBlockView>(className: HoveredClass).ToList());
        }

        [Test]
        public void Hover_UnderlinesWhatClickChanges()
        {
            var view = Show(
                "S:\n    move [hero] to [nearest of [free slots] to [iterating card]]\n    add 1 to [active card].charges\n");

            view.Hover(FindSegment(view, "nearest of"));
            Assert.That(GetUnderlined(view), Is.EqualTo(new[] { "nearest of", "to" }));

            view.Hover(FindSegment(view, "free slots"));
            Assert.That(GetUnderlined(view), Is.EqualTo(new[] { "free slots" }));

            view.Hover(FindSegment(view, ".charges"));
            Assert.That(GetUnderlined(view), Is.EqualTo(new[] { "active card", ".charges" }));

            view.Hover(FindSegment(view, "active card"));
            Assert.That(GetUnderlined(view), Is.EqualTo(new[] { "active card" }));

            view.Hover(FindSegment(view, "add"));
            Assert.IsEmpty(GetUnderlined(view), "words of the command");
        }

        [UnityTest]
        public IEnumerator Pointer_SelectsHoversAndUnfolds()
        {
            var view = Show(Text);
            var window = ControlsTestKit.OpenWindow(view);
            try
            {
                var command = FindBlock(view, "end turn");
                for (var i = 0; i < 100 && !ControlsTestKit.IsLaidOut(command); i++)
                    yield return null;

                ControlsTestKit.Click(command);
                Assert.AreSame(command.Block, view.Selected);

                var titled = FindTitled(view);
                ControlsTestKit.Click(titled.TitleRow);
                Assert.AreSame(titled.Block, view.Selected);
                Assert.IsTrue(titled.IsExpanded);

                ControlsTestKit.SendPointer(view.panel.visualTree, EventType.MouseMove, command.worldBound.center);
                Assert.IsTrue(command.ClassListContains(HoveredClass));

                var link = FindSegment(view, "Next");
                for (var i = 0; i < 100 && !ControlsTestKit.IsLaidOut(link); i++)
                    yield return null;

                var source = new Event
                {
                    type = EventType.MouseDown,
                    mousePosition = link.worldBound.center,
                    clickCount = 1,
                    modifiers = EventModifiers.Control,
                };
                using (var evt = PointerDownEvent.GetPooled(source))
                    view.panel.visualTree.SendEvent(evt);

                Assert.IsTrue(view.Sections[1].IsExpanded, "Ctrl+click on the reference");
                Assert.AreSame(titled.Block, view.Selected, "the reference is opened, not selected");
            }
            finally
            {
                window.Close();
            }
        }

#endregion


#region Navigation

        [Test]
        public void Link_ThisFile_UnfoldsSection_OtherFile_Event()
        {
            var view = Show(Text);
            var opened = new List<string>();
            view.LinkOpened += target => opened.Add(target.ToString());

            view.OpenLink(new SectionRef("Next"));
            Assert.IsTrue(view.Sections[1].IsExpanded);
            Assert.IsEmpty(opened);
            view.OpenLink(new SectionRef(m_FileId, "Next"));
            Assert.IsEmpty(opened);

            view.OpenLink(new SectionRef("Cards", "HeroStep"));
            Assert.That(opened, Is.EqualTo(new[] { "Cards.HeroStep" }));

            LogAssert.Expect(LogType.Warning, $"[Scripts] Section 'Missing' is not found in '{m_FileId}'");
            Assert.IsFalse(view.GoToSection("Missing"));
        }

        [Test]
        public void FirstError_UnfoldedAndSelected()
        {
            var view = Show("/// Hook\nS:\n    /// Outer\n    parallel\n        /// Inner\n        move [] to [hand]\n");

            view.GoToFirstError();

            Assert.AreEqual("move card to hand", view.Selected.Text);
            Assert.IsTrue(FindBlock(view, "move card to hand").IsExpanded);
            Assert.IsNotNull(FindSegment(view, "card"));
        }

        [Test]
        public void StructureError_SourceLinesWithReason()
        {
            var view = Show("S:\n    end turn\nend turn\n");

            var sources = view.Query<Label>(className: "script-source").ToList().Select(label => label.text);
            Assert.That(sources, Is.EqualTo(new[] { "1", "S:", "2", "    end turn", "3", "end turn" }));
            StringAssert.StartsWith("line 3, column 1:", view.Q<Label>(className: "script-error-note").text);
            Assert.DoesNotThrow(view.GoToFirstError);
        }

#endregion


#region File

        [Test]
        public void File_ChangedOutside_IsShown()
        {
            File.WriteAllText(m_Path, "S:\n    end turn\n");
            var file = new ScriptFileView(m_Path);
            Assert.AreEqual("end turn", file.View.Document.GetBlocks().Single().Text);
            Assert.AreEqual("no errors", file.Q<Button>(className: "script-file__errors").text);
            Assert.IsFalse(file.Refresh());

            // Время записи другое, текст тот же: рисовать нечего
            var document = file.View.Document;
            File.SetLastWriteTimeUtc(m_Path, DateTime.UtcNow.AddSeconds(5));
            Assert.IsFalse(file.Refresh());
            Assert.AreSame(document, file.View.Document);

            File.WriteAllText(m_Path, "S:\n    flip []\n");
            File.SetLastWriteTimeUtc(m_Path, DateTime.UtcNow.AddSeconds(10));
            Assert.IsTrue(file.Refresh());
            Assert.AreEqual("flip card", file.View.Document.GetBlocks().Single().Text);
            Assert.AreEqual("● 1 error ›", file.Q<Button>(className: "script-file__errors").text);

            File.Delete(m_Path);
            Assert.IsTrue(file.Refresh());
            StringAssert.StartsWith("File not found", file.View.Document.Blocker);
        }

        [Test]
        public void Link_OtherFile_SelectsIt_ItsEditorOpensSection()
        {
            var selected = Selection.activeObject;
            File.WriteAllText(m_Path, "S:\n    call Cards.HeroStep\n");
            var state = new ScriptViewState("Cards");
            try
            {
                new ScriptFileView(m_Path).View.OpenLink(new SectionRef("Cards", "HeroStep"));

                Assert.AreEqual("Cards", Selection.activeObject.name);
                Assert.AreEqual("HeroStep", state.TargetSection);
                var file = new ScriptFileView(AssetDatabase.GetAssetPath(Selection.activeObject));
                Assert.IsTrue(file.View.Sections.Single(view => view.Section.Name == "HeroStep").IsExpanded);
                Assert.IsNull(state.TargetSection);
            }
            finally
            {
                state.TargetSection = null;
                Selection.activeObject = selected;
            }
        }

        [Test]
        public void TargetSection_OpensInEditorShownBefore()
        {
            File.WriteAllText(m_Path, "/// Title\nS:\n    end turn\n");
            var file = new ScriptFileView(m_Path);
            Assert.IsFalse(file.View.Sections[0].IsExpanded);

            var state = new ScriptViewState(m_FileId) { TargetSection = "S" };
            file.Check();

            Assert.IsTrue(file.View.Sections[0].IsExpanded);
            Assert.IsNull(state.TargetSection);
        }

        [UnityTest]
        public IEnumerator TargetSection_IsScrolledTo_WhenEditorOpens()
        {
            var sections = Enumerable.Range(0, 100).Select(i => $"S{i}:\n    end turn\n");
            File.WriteAllText(m_Path, string.Join("\n", sections));
            new ScriptViewState(m_FileId).TargetSection = "S90";
            var scroll = new ScrollView();
            scroll.style.flexGrow = 1f;
            var file = new ScriptFileView(m_Path);
            scroll.Add(file);
            var window = ControlsTestKit.OpenWindow(scroll);
            try
            {
                for (var i = 0; i < 100 && scroll.scrollOffset.y <= 0f; i++)
                    yield return null;

                var header = file.View.Sections[90].Header;
                Assert.IsTrue(scroll.contentViewport.worldBound.Overlaps(header.worldBound), $"offset {scroll.scrollOffset.y}");
            }
            finally
            {
                window.Close();
            }
        }

        [Test]
        public void Inspector_OfScriptFile_IsFileView()
        {
            var path = $"{ContentRegistryBuilder.ContentRoot}/Content/Scripts/Cards.script";
            var editor = UnityEditor.Editor.CreateEditor(AssetImporter.GetAtPath(path));
            try
            {
                var file = (ScriptFileView)editor.CreateInspectorGUI();

                Assert.AreEqual("Cards", file.View.Document.FileId);
                Assert.IsNull(file.View.Document.Blocker);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(editor);
            }
        }

#endregion
    }
}
