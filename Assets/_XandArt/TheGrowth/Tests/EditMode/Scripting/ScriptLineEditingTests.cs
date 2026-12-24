using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Tests.EditMode.Controls;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Правка строк в окне: перетаскивание, клавиши, кнопки, меню, поля; каждое действие - один шаг Undo. Файл - временный
    public sealed class ScriptLineEditingTests
    {
        private const string Text = "S:\n    end turn\n    if []\n        autosave\n    // note\n\nT:\n    reveal [hero]\n";

        private string m_Path;
        private string m_Buffer;
        private EditorWindow m_Window;
        private ScriptFileView m_File;

        private string FileText => File.ReadAllText(m_Path);

        private ScriptView View => m_File.View;

        [SetUp]
        public void SetUp()
        {
            m_Buffer = EditorGUIUtility.systemCopyBuffer;
            m_Path = $"Temp/Test_{Guid.NewGuid():N}{ScriptSyntax.ScriptExtension}";
        }

        [TearDown]
        public void TearDown()
        {
            EditorGUIUtility.systemCopyBuffer = m_Buffer;
            foreach (var popup in Resources.FindObjectsOfTypeAll<SearchPopup>())
                popup.Close();

            if (m_Window != null)
                m_Window.Close();

            var history = ScriptFileHistory.Get(m_Path);
            Undo.ClearUndo(history);
            UnityEngine.Object.DestroyImmediate(history);
            File.Delete(m_Path);
        }

        private IEnumerator Open(string text, bool isScrolled = false)
        {
            File.WriteAllText(m_Path, text);
            m_File = new ScriptFileView(m_Path);
            VisualElement content = m_File;
            if (isScrolled)
            {
                content = new ScrollView { style = { height = 300f, flexGrow = 0f } };
                content.Add(m_File);
            }

            m_Window = ControlsTestKit.OpenWindow(content);
            yield return ControlsTestKit.WaitFor(() => ControlsTestKit.IsLaidOut(m_File));
            yield return null;
        }

        private ScriptBlockView FindView(string path)
        {
            var view = View.FindView(View.Document.GetBlocks().First(block => block.Path == path));
            Assert.IsNotNull(view, path);
            return view;
        }

        private static VisualElement GetHandle(ScriptBlockView view)
        {
            return view.Head.Q(className: ScriptRowView.HandleClass);
        }

        // Действие уже выполнено: текст expected, один Undo возвращает before
        private void AssertStep(string expected, string before)
        {
            Assert.AreEqual(expected, FileText);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.AreEqual(before, FileText);
            Undo.PerformRedo();
            Assert.AreEqual(expected, FileText);
        }

        private string GetMessage()
        {
            var box = m_File.Q<HelpBox>(className: "script-file__message");
            return box.ClassListContains("growth-hidden") ? null : box.text;
        }

#region Dragging

        private void Press(ScriptBlockView view)
        {
            // Хэндл виден и ловит указатель только под курсором или у выбранного
            var center = GetHandle(view).worldBound.center;
            ControlsTestKit.SendPointer(view.panel.visualTree, EventType.MouseDown, center);
        }

        private void Drag(Vector2 position)
        {
            ControlsTestKit.SendPointer(View.panel.visualTree, EventType.MouseDrag, position);
        }

        private void Release(Vector2 position)
        {
            ControlsTestKit.SendPointer(View.panel.visualTree, EventType.MouseUp, position);
        }

        private IEnumerator SelectAndWait(string path)
        {
            View.Select(FindView(path).Block);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Drag_ToEndOfNestedBlock_ThenLevelByCursor()
        {
            yield return Open(Text);
            yield return SelectAndWait("T/0");
            var bottom = FindView("S/1/OnTrue/0").worldBound.yMax;
            var nested = new Vector2(GetHandle(FindView("S/1/OnTrue/0")).worldBound.center.x, bottom);
            var outer = new Vector2(GetHandle(FindView("S/1")).worldBound.center.x, bottom);

            Press(FindView("T/0"));
            Drag(nested);
            Assert.IsNotNull(View.Q(className: "script-drop-line"));
            Assert.IsNotNull(View.Q(className: "script-drag-ghost"));
            Assert.AreEqual(Text, FileText, "nothing moves before the release");
            Release(nested);

            const string expected = "S:\n    end turn\n    if []\n        autosave\n        reveal [hero]\n    // note\n\nT:\n";
            Assert.AreEqual("S/1/OnTrue/1", View.Selected.Path);
            AssertStep(expected, Text);
            Assert.IsNull(View.Q(className: "script-drop-line"));
            Assert.IsNull(View.Q(className: "script-drag-ghost"));

            Undo.PerformUndo();
            yield return SelectAndWait("T/0");
            Press(FindView("T/0"));
            Drag(outer);
            Release(outer);
            Assert.AreEqual(
                "S:\n    end turn\n    if []\n        autosave\n    reveal [hero]\n    // note\n\nT:\n",
                FileText);
        }

        [UnityTest]
        public IEnumerator Drag_OverItself_MovesNothing()
        {
            yield return Open("S:\n    if []\n        autosave\n        end turn\n");
            yield return SelectAndWait("S/0");
            var inside = FindView("S/0/OnTrue/1").worldBound.center;

            Press(FindView("S/0"));
            Drag(inside);
            Release(inside);

            Assert.AreEqual("S:\n    if []\n        autosave\n        end turn\n", FileText);
            Assert.IsNull(GetMessage());
        }

        [UnityTest]
        public IEnumerator Drag_Escape_Cancels()
        {
            yield return Open(Text);
            yield return SelectAndWait("S/0");
            var end = FindView("S/2").worldBound.center + Vector2.up * 8f;
            Press(FindView("S/0"));
            Drag(end);

            SendKey(KeyCode.Escape, EventModifiers.None);
            Assert.IsNull(View.Q(className: "script-drop-line"));
            Release(end);

            Assert.AreEqual(Text, FileText);
        }

        // Справа, слева и далеко внизу - другие окна
        [UnityTest]
        public IEnumerator Drag_ReleasedOutside_MovesNothing()
        {
            yield return Open(Text);
            var bounds = View.worldBound;
            var row = FindView("S/2").worldBound.yMax;
            var points = new[]
            {
                new Vector2(bounds.xMax + 30f, row),
                new Vector2(bounds.xMin - 30f, row),
                new Vector2(bounds.center.x, bounds.yMax + 200f),
            };
            foreach (var point in points)
            {
                yield return SelectAndWait("S/0");
                Press(FindView("S/0"));
                Drag(new Vector2(bounds.center.x, row));
                Drag(point);
                Assert.IsTrue(View.Q(className: "script-drop-line").ClassListContains("growth-hidden"));
                Release(point);

                Assert.AreEqual(Text, FileText, point.ToString());
            }
        }

        // Кнопку отпустили в другой программе: отпускание сюда не пришло
        [UnityTest]
        public IEnumerator Drag_MoveWithoutButton_Cancels()
        {
            yield return Open(Text);
            yield return SelectAndWait("S/0");
            var end = FindView("S/2").worldBound.center + Vector2.up * 8f;
            Press(FindView("S/0"));
            Drag(end);

            using (var evt = PointerMoveEvent.GetPooled(new ReleasedPointer(end)))
                View.panel.visualTree.SendEvent(evt);

            Assert.IsNull(View.Q(className: "script-drag-ghost"));
            Release(end);
            Assert.AreEqual(Text, FileText);
        }

        [UnityTest]
        public IEnumerator Drag_Wheel_LineFollowsPointer()
        {
            yield return Open("S:\n" + string.Concat(Enumerable.Repeat("    end turn\n", 40)), isScrolled: true);
            yield return SelectAndWait("S/0");
            var scroll = m_File.GetFirstAncestorOfType<ScrollView>();
            var pointer = FindView("S/3").worldBound.center;
            Press(FindView("S/0"));
            Drag(pointer);

            scroll.scrollOffset = new Vector2(0f, 200f);
            yield return null;
            yield return null;

            var line = View.Q(className: "script-drop-line").worldBound.center.y;
            Assert.AreEqual(pointer.y, line, 20f);
            Release(pointer);
        }

        [UnityTest]
        public IEnumerator Drag_TitledBlock_HandleDoesNotUnfold()
        {
            yield return Open("S:\n    /// Title\n    if []\n        autosave\n    end turn\n");
            yield return SelectAndWait("S/0");
            var view = FindView("S/0");
            var handle = GetHandle(view).worldBound.center;

            Press(view);
            Release(handle);
            Assert.IsFalse(view.IsExpanded);
            Assert.AreEqual("S/0", View.Selected.Path);

            var end = FindView("S/1").worldBound.center + Vector2.up * 8f;
            Press(view);
            Drag(end);
            Release(end);
            Assert.AreEqual("S:\n    end turn\n    /// Title\n    if []\n        autosave\n", FileText);
            Assert.IsFalse(FindView("S/1").IsExpanded);
        }

        [UnityTest]
        public IEnumerator Drag_Operand_OnlyInItsList()
        {
            const string text = "S:\n    if [[[chance 1%] or [chance 2%]] or [chance 3%]]\n        end turn\n    autosave\n";
            yield return Open(text);
            yield return SelectAndWait("S/0/Condition/0");
            var end = FindView("S/1").worldBound.center;

            Press(FindView("S/0/Condition/0"));
            Drag(end);
            Release(end);

            AssertStep(
                "S:\n    if [[[chance 2%] or [chance 3%]] or [chance 1%]]\n        end turn\n    autosave\n",
                text);
            Assert.AreEqual("S/0/Condition/2", View.Selected.Path);
        }

        [UnityTest]
        public IEnumerator Drag_ReadOnly_DoesNothing()
        {
            yield return Open(Text);
            yield return SelectAndWait("S/0");
            m_File.View.IsEditable = false;
            var end = FindView("S/2").worldBound.center + Vector2.up * 8f;

            Press(FindView("S/0"));
            Drag(end);
            Release(end);

            Assert.AreEqual(Text, FileText);
        }

        [Test]
        public void DropSlot_ByHeightThenByLevel()
        {
            var slots = new[]
            {
                new ScriptDropSlot(null, 0, new Vector2(10f, 0f)),
                new ScriptDropSlot(null, 1, new Vector2(10f, 60f)),
                new ScriptDropSlot(null, 2, new Vector2(29f, 58f)),
                new ScriptDropSlot(null, 3, new Vector2(48f, 58f)),
            };

            Assert.AreEqual(0, FindSlot(slots, 100f, 20f));
            Assert.AreEqual(3, FindSlot(slots, 100f, 59f));
            Assert.AreEqual(2, FindSlot(slots, 35f, 64f));
            Assert.AreEqual(1, FindSlot(slots, 15f, 57f));
            Assert.AreEqual(1, FindSlot(slots, 0f, 57f), "left of all levels: the outer one");
            Assert.IsNull(ScriptDropTool.Find(Array.Empty<ScriptDropSlot>(), Vector2.zero));
        }

        private static int FindSlot(ScriptDropSlot[] slots, float x, float y)
        {
            return ScriptDropTool.Find(slots, new Vector2(x, y)).Index;
        }

#endregion


#region Keys

        // Как пункт меню Edit или его клавиша
        private bool Execute(string command, VisualElement target = null)
        {
            target ??= View;
            bool isHandled;
            using (var validate = ValidateCommandEvent.GetPooled(command))
            {
                validate.target = target;
                target.SendEvent(validate);
                isHandled = validate.isPropagationStopped;
            }

            using (var execute = ExecuteCommandEvent.GetPooled(command))
            {
                execute.target = target;
                target.SendEvent(execute);
                Assert.AreEqual(isHandled, execute.isPropagationStopped, command);
            }

            return isHandled;
        }

        private void SendKey(KeyCode key, EventModifiers modifiers)
        {
            using (var evt = KeyDownEvent.GetPooled('\0', key, modifiers))
            {
                evt.target = View;
                View.SendEvent(evt);
            }
        }

        [UnityTest]
        public IEnumerator Keys_CopyPasteDuplicateDelete()
        {
            yield return Open(Text);
            ControlsTestKit.Click(FindView("S/1").Rows[0].Segments[0]);
            Assert.IsTrue(View.HasKeyboardFocus, "a click gives the focus to the editor");
            Assert.AreEqual("S/1", View.Selected.Path);

            Assert.IsTrue(Execute("Copy"));
            Assert.AreEqual("if []\n    autosave\n", EditorGUIUtility.systemCopyBuffer);

            View.Select(FindView("T/0").Block);
            Assert.IsTrue(Execute("Paste"));
            var pasted = Text + "    if []\n        autosave\n";
            AssertStep(pasted, Text);
            Assert.AreEqual("T/1", View.Selected.Path);

            Execute("Duplicate");
            AssertStep(pasted + "    if []\n        autosave\n", pasted);

            Execute("SoftDelete");
            Execute("Delete");
            AssertStep(Text, pasted);
            Assert.IsTrue(View.HasKeyboardFocus);
        }

        // Вырезать и вставить: ID строки тот же; каждое - один шаг
        [UnityTest]
        public IEnumerator Keys_Cut_ThenPaste()
        {
            const string text = "S:\n    /// Title\n    if [] #abc123\n        autosave\n    end turn\n";
            yield return Open(text);
            View.Select(FindView("S/0").Block);

            Assert.IsTrue(Execute("Cut"));
            Assert.AreEqual("S/0", View.Selected.Path);
            AssertStep("S:\n    end turn\n", text);

            View.Select(FindView("S/0").Block);
            Execute("Paste");
            Assert.AreEqual("S:\n    end turn\n    /// Title\n    if [] #abc123\n        autosave\n", FileText);
        }

        [UnityTest]
        public IEnumerator Keys_Cut_BrokenIsRefused_ValueIsCut()
        {
            const string text = "S:\n    if [[chance 1%] or [chance 2%]]\n        jump [x\n";
            yield return Open(text);
            EditorGUIUtility.systemCopyBuffer = "old";
            View.Select(FindView("S/0").Block);
            Execute("Cut");
            Assert.AreEqual(text, FileText);
            Assert.AreEqual("old", EditorGUIUtility.systemCopyBuffer);
            StringAssert.Contains("not cut", GetMessage());

            View.Select(FindView("S/0/Condition/0").Block);
            Execute("Cut");
            Assert.AreEqual("S:\n    if [chance 2%]\n        jump [x\n", FileText);
            Assert.AreEqual("[chance 1%]", EditorGUIUtility.systemCopyBuffer);
        }

        [UnityTest]
        public IEnumerator Keys_ToggleComment()
        {
            yield return Open(Text);
            View.Select(FindView("S/1").Block);

            SendKey(KeyCode.Slash, EventModifiers.Control);
            AssertStep(Text.Replace("    if []\n        autosave\n", "    // if []\n    //     autosave\n"), Text);

            View.Select(FindView("S/2").Block);
            SendKey(KeyCode.Slash, EventModifiers.Control);
            Assert.AreEqual(Text, FileText);

            View.Select(FindView("S/2").Block);
            SendKey(KeyCode.Slash, EventModifiers.Control);
            Assert.AreEqual(Text, FileText);
            StringAssert.Contains("not a command", GetMessage());
        }

        [UnityTest]
        public IEnumerator Keys_BadClipboard_ReasonIsShown()
        {
            yield return Open(Text);
            View.Select(FindView("S/0").Block);
            EditorGUIUtility.systemCopyBuffer = "some text";

            Assert.IsTrue(Execute("Paste"));

            Assert.AreEqual(Text, FileText);
            StringAssert.Contains("not pasted", GetMessage());
            Execute("Duplicate");
            Assert.IsNull(GetMessage());
        }

        [UnityTest]
        public IEnumerator Keys_NotInTextField_NotFolded_NotReadOnly()
        {
            yield return Open(Text);
            Assert.IsTrue(Execute("Delete"), "nothing is selected");

            ControlsTestKit.Click(View.Query<ScriptSegmentView>().Where(item => item.Segment.Text == "condition").First());
            foreach (var popup in Resources.FindObjectsOfTypeAll<SearchPopup>())
                popup.Close();

            View.Select(FindView("S/0").Block);
            var field = new TextField();
            View.Add(field);
            Assert.IsFalse(Execute("Delete", field));

            View.Sections[0].IsExpanded = false;
            Assert.IsTrue(Execute("Delete"), "the selected block is folded");
            Assert.AreEqual(Text, FileText);

            View.Sections[0].IsExpanded = true;
            View.IsEditable = false;
            Assert.IsTrue(Execute("Delete"));
            Assert.IsTrue(Execute("Copy"));
            Assert.IsFalse(Execute("SelectAll"), "other commands are not for the editor");
            Assert.AreEqual(Text, FileText);
        }

        // Нечего выполнить - команда все равно не уходит в Unity: там она удалила бы выбранный ассет
        [UnityTest]
        public IEnumerator Keys_NothingToDo_AreNotPassedToUnity()
        {
            yield return Open("S:\n    if [[chance 1%] or [chance 2%]]\n        end turn\n");
            View.Select(FindView("S/0/Condition/0").Block);
            var text = FileText;
            Assert.IsTrue(Execute("Duplicate"), "an operand is not duplicated");
            Assert.AreEqual(text, FileText);

            View.Select(FindView("S/0").Block);
            yield return null;
            yield return null;
            Assert.IsTrue(Execute("SoftDelete", GetAddButtons(View)[0]), "a focused button");
            Assert.IsTrue(Execute("SoftDelete", m_File.Q<Button>(className: "script-file__open")), "a button of the header");
            Assert.AreEqual(text, FileText);

            Assert.IsTrue(Execute("SoftDelete"));
            Assert.AreEqual("S:\n", FileText);
            Assert.IsTrue(Execute("SoftDelete"), "the last command is already deleted");
            Assert.AreEqual("S:\n", FileText);
        }

        [UnityTest]
        public IEnumerator Keys_Operand_IsDeletedAsValue()
        {
            yield return Open("S:\n    if [[chance 1%] or [chance 2%]]\n        end turn\n");
            View.Select(FindView("S/0/Condition/0").Block);

            Execute("SoftDelete");

            Assert.AreEqual("S:\n    if [chance 2%]\n        end turn\n", FileText);
        }

#endregion


#region Buttons

        private static void Click(VisualElement button)
        {
            using (var evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
        }

        private static void Pick(string name)
        {
            var popup = Resources.FindObjectsOfTypeAll<SearchPopup>().Single();
            var list = popup.rootVisualElement.Q<SearchPopupView>();
            list.SetQuery(name);
            Assert.AreEqual(name, list.List.Highlighted?.Name);
            list.PickHighlighted();
        }

        private Button[] GetAddButtons(VisualElement element)
        {
            return element.Query<Button>(className: "script-add__button")
                .Where(button => button.parent.resolvedStyle.display == DisplayStyle.Flex && View.IsUnfolded(button))
                .ToList()
                .ToArray();
        }

        [UnityTest]
        public IEnumerator AddButtons_OfSelectedBlock()
        {
            yield return Open(Text);
            Assert.IsEmpty(GetAddButtons(View));

            yield return SelectAndWait("S/1");
            var buttons = GetAddButtons(View);
            Assert.That(buttons.Select(button => button.text), Is.EqualTo(new[] { "+ command", "+ else", "+ command" }));
            Assert.Greater(buttons[0].worldBound.xMin, buttons[2].worldBound.xMin, "the first is inside the block");

            Click(buttons[1]);
            Pick("end turn");
            var added = Text.Replace("        autosave\n", "        autosave\n    else\n        end turn\n");
            Assert.AreEqual("S/1/OnFalse/0", View.Selected.Path);
            AssertStep(added, Text);

            // У команды без блоков - следующая за ней
            yield return SelectAndWait("S/1/OnFalse/0");
            Click(GetAddButtons(View).Single());
            Pick("autosave");
            Assert.AreEqual(added.Replace("else\n        end turn\n", "else\n        end turn\n        autosave\n"), FileText);
        }

        // Комментарий, неразобранные строки, команды с одним и двумя блоками: кнопка после команды - последняя
        [UnityTest]
        public IEnumerator AddButton_AfterAnyCommand()
        {
            var commands = new[]
            {
                "    // note\n",
                "    else\n        autosave\n",
                "    if []\n        autosave\n    else\n        reveal [hero]\n",
                "    jump [x\n        autosave\n",
                "    background\n        autosave\n",
            };
            yield return Open("S:\n" + string.Concat(commands));

            // Снизу вверх: номера команд выше не меняются
            for (var i = commands.Length - 1; i >= 0; i--)
            {
                yield return SelectAndWait($"S/{i}");
                Click(GetAddButtons(View).Last());
                Pick("end turn");
                Assert.IsNull(GetMessage());
                Assert.AreEqual($"S/{i + 1}", View.Selected.Path);
                commands[i] += "    end turn\n";
                Assert.AreEqual("S:\n" + string.Concat(commands), FileText);
            }
        }

        // Узел, операнд и неразобранное свойство - не строки списка команд
        [UnityTest]
        public IEnumerator AddButton_NotAfterExpression()
        {
            yield return Open("AllowedMoves -> [bad]\n\nS:\n    if [[chance 1%] or [chance 2%]]\n        autosave\n");

            yield return SelectAndWait("S/0/Condition");
            Assert.AreEqual("+ operand", GetAddButtons(View).Single().text);

            yield return SelectAndWait("S/0/Condition/0");
            Assert.IsEmpty(GetAddButtons(View));

            yield return SelectAndWait("AllowedMoves ->/0");
            Assert.IsEmpty(GetAddButtons(View));
        }

        [UnityTest]
        public IEnumerator AddButtons_TitledBlock()
        {
            const string text = "S:\n    /// Title\n    if []\n        autosave\n";
            yield return Open(text);
            FindView("S/0").SetExpanded(true);
            yield return SelectAndWait("S/0");

            Assert.That(
                GetAddButtons(View).Select(button => button.text),
                Is.EqualTo(new[] { "+ command", "+ else", "+ command" }));
            var remove = FindView("S/0").Query(className: "script-row__remove").ToList();
            Assert.AreEqual(Visibility.Visible, remove[0].resolvedStyle.visibility);

            // Свернутая: новая команда - после нее, а не внутри
            FindView("S/0").SetExpanded(false);
            yield return null;
            yield return null;
            Click(GetAddButtons(View).Single());
            Pick("end turn");
            AssertStep(text + "    end turn\n", text);
            Assert.IsFalse(FindView("S/0").IsExpanded);
        }

        [UnityTest]
        public IEnumerator EmptySection_HasButton_WithoutSelection()
        {
            yield return Open("S:\n");
            Click(GetAddButtons(View).Single());
            Pick("end turn");
            AssertStep("S:\n    end turn\n", "S:\n");

            View.IsEditable = false;
            yield return null;
            Assert.IsEmpty(GetAddButtons(View));
        }

        [UnityTest]
        public IEnumerator RemoveButton_DeletesCommandAndBrokenProperty()
        {
            const string text = "AllowedMoves -> [bad]\n\nS:\n    jump [x\n    end turn\n";
            yield return Open(text);

            View.RequestDelete(FindView("S/0").Block);
            AssertStep("AllowedMoves -> [bad]\n\nS:\n    end turn\n", text);

            View.RequestDelete(FindView("AllowedMoves ->/0").Block);
            Assert.AreEqual("S:\n    end turn\n", FileText);
        }

        [UnityTest]
        public IEnumerator CustomSection_NameIsTyped()
        {
            yield return Open(Text);
            Click(View.Q<Button>(className: "script-view__add-section"));
            Pick("Section…");
            var field = View.Q<ScriptLiteralField>();

            field.Input.value = "S";
            StringAssert.Contains("already exists", field.Submit());
            field.Input.value = "Spend";
            Assert.IsNull(field.Submit());

            AssertStep(Text + "\nSpend:\n", Text);
            Assert.IsNull(View.Q<ScriptLiteralField>());
        }

#endregion


#region Titles and menu

        private DropdownMenuAction[] GetMenu(VisualElement element)
        {
            var menu = new DropdownMenu();
            View.FillMenu(menu, element);
            menu.PrepareForDisplay(null);
            return menu.MenuItems().OfType<DropdownMenuAction>().ToArray();
        }

        private void EnterTitle(VisualElement element, string title)
        {
            GetMenu(element).First(item => item.name == "Name block…").Execute();
            var field = View.Q<ScriptLiteralField>();
            field.Input.value = title;
            Assert.IsNull(field.Submit());
        }

        // Блок не сворачивается сам: ни новый заголовок, ни измененный, ни перенос на другое место
        [UnityTest]
        public IEnumerator Name_KeepsFold()
        {
            yield return Open(Text);
            EnterTitle(FindView("S/1").Rows[0], "One");
            AssertStep(Text.Replace("    if", "    /// One\n    if"), Text);
            Assert.IsTrue(FindView("S/1").IsExpanded);

            EnterTitle(FindView("S/1").TitleRow, "Two");
            Assert.AreEqual(Text.Replace("    if", "    /// Two\n    if"), FileText);
            Assert.IsTrue(FindView("S/1").IsExpanded);

            FindView("S/1").SetExpanded(false);
            EnterTitle(FindView("S/1").TitleRow, "Three");
            Assert.IsFalse(FindView("S/1").IsExpanded);

            EnterTitle(FindView("S/1").TitleRow, "");
            Assert.AreEqual(Text, FileText);
        }

        [UnityTest]
        public IEnumerator Name_Section_KeepsFold()
        {
            yield return Open(Text);

            EnterTitle(View.Sections[0].Header, "Title");

            AssertStep("/// Title\n" + Text, Text);
            Assert.IsTrue(View.Sections[0].IsExpanded);
        }

        // Два блока с одинаковым заголовком: свернутость едет вместе с блоком
        [UnityTest]
        public IEnumerator Fold_FollowsMovedBlock()
        {
            yield return Open("S:\n    /// T\n    autosave\n    /// T\n    end turn\n");
            FindView("S/1").SetExpanded(true);

            Execute("Paste");
            View.Select(FindView("S/0").Block);
            Execute("Delete");

            Assert.AreEqual("S:\n    /// T\n    end turn\n", FileText);
            Assert.IsTrue(FindView("S/0").IsExpanded);
        }

        [UnityTest]
        public IEnumerator Menu_SectionAndLink()
        {
            yield return Open("S:\n    call T\n    // note\n\nT:\n    end turn\n");
            Assert.That(
                GetMenu(View.Sections[0].Header).Select(item => item.name),
                Is.EqualTo(new[] { "Paste", "Name block…", "Delete" }));
            Assert.AreEqual("Go to section", GetMenu(FindView("S/0").Rows[0].Segments[0]).Last().name);
            Assert.AreEqual("Go to section", GetMenu(FindView("S/0").Rows[0].Segments[1]).Last().name);

            var comment = GetMenu(FindView("S/1").Rows[0]);
            Assert.AreEqual("Uncomment", comment.Last().name);
            Assert.AreEqual(
                DropdownMenuAction.Status.Disabled,
                comment.First(item => item.name == "Name block…").status);

            GetMenu(View.Sections[1].Header).Last().Execute();
            Assert.AreEqual("S:\n    call T\n    // note\n", FileText);
        }

        // Переимпорт создает инспектор заново: клавиши продолжают работать
        [UnityTest]
        public IEnumerator Focus_PassedToRecreatedInspector()
        {
            yield return Open(Text);
            ControlsTestKit.Click(FindView("S/0").Rows[0].Segments[0]);
            Execute("Duplicate");

            var parent = m_File.parent;
            m_File.RemoveFromHierarchy();
            m_File = new ScriptFileView(m_Path);
            parent.Add(m_File);
            yield return ControlsTestKit.WaitFor(() => View.HasKeyboardFocus);

            Assert.IsTrue(View.HasKeyboardFocus);
            Assert.AreEqual("S/1", View.Selected.Path);
        }

#endregion

        // Указатель без нажатых кнопок
        private sealed class ReleasedPointer : IPointerEvent
        {
            public ReleasedPointer(Vector2 position)
            {
                this.position = position;
            }

            public int pointerId => PointerId.mousePointerId;

            public string pointerType => UnityEngine.UIElements.PointerType.mouse;

            public bool isPrimary => true;

            public int button => -1;

            public int pressedButtons => 0;

            public Vector3 position { get; }

            public Vector3 localPosition => position;

            public Vector3 deltaPosition => default;

            public float deltaTime => 0f;

            public int clickCount => 0;

            public float pressure => 0f;

            public float tangentialPressure => 0f;

            public float altitudeAngle => 0f;

            public float azimuthAngle => 0f;

            public float twist => 0f;

            public Vector2 tilt => default;

            public PenStatus penStatus => default;

            public Vector2 radius => default;

            public Vector2 radiusVariance => default;

            public EventModifiers modifiers => EventModifiers.None;

            public bool shiftKey => false;

            public bool ctrlKey => false;

            public bool commandKey => false;

            public bool altKey => false;

            public bool actionKey => false;
        }
    }
}
