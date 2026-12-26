using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
    // Запись правок в файл: Undo, чужая правка, выбор после записи, клик и ввод в окне. Файлы - только временные
    public sealed class ScriptFileEditingTests
    {
        private const string Text = "S:\n    add 1 to turns left\n    // note\n    reveal [hero]\n";

        private string m_FileId;
        private string m_Path;
        private EditorWindow m_Window;

        [SetUp]
        public void SetUp()
        {
            m_FileId = $"Test_{Guid.NewGuid():N}";
            m_Path = $"Temp/{m_FileId}{ScriptSyntax.ScriptExtension}";
            File.WriteAllText(m_Path, Text);
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Window != null)
                m_Window.Close();

            foreach (var popup in Resources.FindObjectsOfTypeAll<SearchPopup>())
                popup.Close();

            var history = ScriptFileHistory.Get(m_Path);
            Undo.ClearUndo(history);
            UnityEngine.Object.DestroyImmediate(history);
            File.Delete(m_Path);
        }

        private static ScriptSegmentView FindSegment(VisualElement view, string text)
        {
            return view.Query<ScriptSegmentView>().Where(item => item.Segment.ToString() == text).First();
        }

        // Правка числа или другого значения, как из списка
        private static bool SetValue(ScriptFileView file, string segment, string text)
        {
            var view = FindSegment(file, segment);
            var place = view.Segment.Place;
            var block = view.GetFirstAncestorOfType<ScriptBlockView>().Block;
            file.View.Select(block);
            var editing = new ScriptTreeEditing(file.Language);
            Assert.IsTrue(editing.TryParse(place, ScriptFileKind.Script, text, out object value, out string error), error);
            return file.Edit("Edit", block.Path, script => editing.Replace(script, place, value));
        }

        // Имя секции с пробелом не читается обратно
        private static bool EditBroken(ScriptFileView file)
        {
            return file.Edit(
                "Edit",
                null,
                script => new ScriptFile(script.Id, new[] { new ScriptSection("a b", script.Sections[0].Commands) }));
        }

        // Время записи - заметно другое
        private void ChangeOutside(string text)
        {
            File.WriteAllText(m_Path, text);
            File.SetLastWriteTimeUtc(m_Path, DateTime.UtcNow.AddSeconds(5));
        }

        private static string GetMessage(ScriptFileView file)
        {
            var box = file.Q<HelpBox>(className: "script-file__message");
            return box.ClassListContains("growth-hidden") ? null : box.text;
        }

        private static void PerformUndo()
        {
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
        }

#region Writing

        [Test]
        public void Edit_WritesCanonicalText_Utf8NoBom_Lf()
        {
            File.WriteAllText(m_Path, "S:\r\n    // ещё\r\n    add   1 to turns left\r\n", new UTF8Encoding(true));
            var file = new ScriptFileView(m_Path);

            Assert.IsTrue(SetValue(file, "1", "2"));

            var expected = new UTF8Encoding(false).GetBytes("S:\n    // ещё\n    add 2 to turns left\n");
            Assert.That(File.ReadAllBytes(m_Path), Is.EqualTo(expected));
            Assert.AreEqual("add 2 to turns left", file.View.Selected.Text);
            Assert.IsNull(GetMessage(file));
        }

        [Test]
        public void Edit_SameTree_FileIsNotTouched()
        {
            const string text = "S:\n    add   1 to turns left\n";
            File.WriteAllText(m_Path, text);
            var file = new ScriptFileView(m_Path);

            Assert.IsTrue(SetValue(file, "1", "1"));

            Assert.AreEqual(text, File.ReadAllText(m_Path));
        }

        [Test]
        public void Edit_ChangedOutside_IsNotOverwritten()
        {
            var file = new ScriptFileView(m_Path);
            const string other = "S:\n    add 1 to turns left\n    end turn\n";
            ChangeOutside(other);

            Assert.IsFalse(SetValue(file, "1", "2"));

            Assert.AreEqual(other, File.ReadAllText(m_Path));
            Assert.AreEqual(other, file.View.Document.Text, "the new text is shown");
            StringAssert.Contains("changed outside", GetMessage(file));
            Assert.IsTrue(SetValue(file, "1", "2"), "the repeated edit is written");
            Assert.IsNull(GetMessage(file));
        }

        // Время записи то же: проверка показанного текста изменения не заметила
        [Test]
        public void Write_ComparesTextOnDisk()
        {
            var history = ScriptFileHistory.Get(m_Path);

            var error = history.Write("S:\n    end turn\n", "S:\n", "Edit");

            StringAssert.Contains("changed outside", error);
            Assert.AreEqual(Text, File.ReadAllText(m_Path));
        }

        [Test]
        public void Edit_BrokenResult_IsNotWritten()
        {
            var file = new ScriptFileView(m_Path);

            Assert.IsFalse(EditBroken(file));

            Assert.AreEqual(Text, File.ReadAllText(m_Path));
            StringAssert.Contains("not written", GetMessage(file));
        }

        [Test]
        public void NotUtf8_ShownWithReason_NotEdited()
        {
            var bytes = new byte[] { (byte)'S', (byte)':', (byte)'\n', 0xCF, 0xF0, 0xE8, (byte)'\n' };
            File.WriteAllBytes(m_Path, bytes);
            var file = new ScriptFileView(m_Path);

            StringAssert.Contains("UTF-8", file.View.Document.Blocker);
            Assert.IsFalse(file.View.IsEditable);
            Assert.IsFalse(file.Edit("Edit", null, script => script));
            Assert.That(File.ReadAllBytes(m_Path), Is.EqualTo(bytes));
        }

        [Test]
        public void Message_IsClearedWhenRedrawn()
        {
            var file = new ScriptFileView(m_Path);
            EditBroken(file);
            Assert.IsNotNull(GetMessage(file));

            ChangeOutside("S:\n    end turn\n");
            file.Check();

            Assert.IsNull(GetMessage(file));
        }

        [Test]
        public void Edit_ShapeSize_ChangesPreview()
        {
            File.WriteAllText(m_Path, "AllowedMoves -> [slots in [square 1 cells] around [hero]]\n");
            var file = new ScriptFileView(m_Path);
            var before = file.View.Document.Sections[0].Preview;

            Assert.IsTrue(SetValue(file, "1", "4"));

            var after = file.View.Document.Sections[0].Preview;
            Assert.IsTrue(after.Contains(after.Center + 4, after.Center));
            Assert.Less(before.Size, after.Size);
        }

#endregion


#region Busy file

        // Файл держит другая программа: читать дает, подменять - нет; share None - не дает и читать
        private FileStream Hold(FileShare share)
        {
            return new FileStream(m_Path, FileMode.Open, FileAccess.Read, share);
        }

        private static Task ReleaseLater(FileStream stream)
        {
            return Task.Delay(100).ContinueWith(_ => stream.Dispose());
        }

        [TestCase(FileShare.Read)]
        [TestCase(FileShare.None)]
        public void Edit_FileHeldBriefly_IsWritten(FileShare share)
        {
            var history = ScriptFileHistory.Get(m_Path);
            var changed = Text.Replace("add 1", "add 2");
            using (var stream = Hold(share))
            {
                var release = ReleaseLater(stream);
                Assert.IsNull(history.Write(Text, changed, "Edit"));
                release.Wait();
            }

            Assert.AreEqual(changed, File.ReadAllText(m_Path));
        }

        // Внешний редактор сохраняет файл, пока правка ждет его
        [Test]
        public void Edit_SavedOutsideWhileWaiting_KeepsOuterText()
        {
            var outer = Text.Replace("add 1", "add 7");
            using (var stream = new FileStream(m_Path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            {
                var save = Task.Delay(100).ContinueWith(_ =>
                {
                    var bytes = Encoding.UTF8.GetBytes(outer);
                    stream.SetLength(0);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Dispose();
                });
                Assert.AreEqual(ScriptFileTool.ChangedOutside, ScriptFileTool.Write(m_Path, Text, Text.Replace("add 1", "add 2")));
                save.Wait();
            }

            Assert.AreEqual(outer, File.ReadAllText(m_Path));
        }

        [Test]
        public void Edit_FileHeldLong_ReasonAndOldText()
        {
            var file = new ScriptFileView(m_Path);
            using (Hold(FileShare.Read))
                Assert.IsFalse(SetValue(file, "1", "2"));

            Assert.AreEqual(Text, File.ReadAllText(m_Path));
            StringAssert.Contains("cannot be written", GetMessage(file));
            Assert.IsTrue(SetValue(file, "1", "2"), "the file is free again");
        }

        [Test]
        public void Undo_FileHeldBriefly_IsApplied()
        {
            var file = new ScriptFileView(m_Path);
            SetValue(file, "1", "2");
            using (var stream = Hold(FileShare.Read))
            {
                var release = ReleaseLater(stream);
                PerformUndo();
                release.Wait();
            }

            Assert.AreEqual(Text, File.ReadAllText(m_Path));
        }

        // Время записи файла то же: показать его должна проверка, а не новое сохранение
        [Test]
        public void Open_FileHeld_IsShownWhenFree()
        {
            ScriptFileView file;
            using (Hold(FileShare.None))
            {
                file = new ScriptFileView(m_Path);
                StringAssert.Contains("cannot be read", file.View.Document.Blocker);
            }

            file.Check();

            Assert.IsNull(file.View.Document.Blocker);
            Assert.AreEqual(Text, file.View.Document.Text);
        }

#endregion


#region Undo

        // Отказанный шаг не должен сработать позже, на чужом Ctrl+Z
        [Test]
        public void Undo_Refused_FileDeleted_NextUndoKeepsFile()
        {
            var file = new ScriptFileView(m_Path);
            SetValue(file, "1", "2");
            var written = File.ReadAllText(m_Path);
            File.Delete(m_Path);
            LogAssert.Expect(LogType.Warning, new Regex("File not found"));
            PerformUndo();

            File.WriteAllText(m_Path, written);
            Assert.IsNull(ScriptFileHistory.Get(m_Path).Apply(null));

            Assert.AreEqual(written, File.ReadAllText(m_Path));
        }

        [Test]
        public void Undo_Refused_FileHeld_NextUndoKeepsFile()
        {
            var file = new ScriptFileView(m_Path);
            SetValue(file, "1", "2");
            var written = File.ReadAllText(m_Path);
            using (Hold(FileShare.None))
            {
                LogAssert.Expect(LogType.Warning, new Regex("cannot be read"));
                PerformUndo();
            }

            Assert.IsNull(ScriptFileHistory.Get(m_Path).Apply(null));

            Assert.AreEqual(written, File.ReadAllText(m_Path));
        }

        [Test]
        public void Undo_Refused_ChangedOutside_WarnsOnce()
        {
            var file = new ScriptFileView(m_Path);
            SetValue(file, "1", "2");
            File.WriteAllText(m_Path, "S:\n    end turn\n");
            LogAssert.Expect(LogType.Warning, new Regex("changed outside"));
            PerformUndo();

            Assert.IsNull(ScriptFileHistory.Get(m_Path).Apply(null));
        }

        [Test]
        public void Undo_Redo_WriteFile()
        {
            var file = new ScriptFileView(m_Path);
            SetValue(file, "1", "2");
            SetValue(file, "2", "3");
            var third = File.ReadAllText(m_Path);

            PerformUndo();
            Assert.AreEqual(Text.Replace("add 1", "add 2"), File.ReadAllText(m_Path));
            PerformUndo();
            Assert.AreEqual(Text, File.ReadAllText(m_Path));
            Undo.PerformRedo();
            Undo.PerformRedo();
            Assert.AreEqual(third, File.ReadAllText(m_Path));

            file.Check();
            Assert.AreEqual(third, file.View.Document.Text);
            Assert.AreEqual("add 3 to turns left", file.View.Selected.Text);
        }

        [Test]
        public void Undo_ChangedOutside_TextIsKept()
        {
            var file = new ScriptFileView(m_Path);
            SetValue(file, "1", "2");
            const string other = "S:\n    end turn\n";
            File.WriteAllText(m_Path, other);

            LogAssert.Expect(LogType.Warning, new Regex("changed outside"));
            PerformUndo();

            Assert.AreEqual(other, File.ReadAllText(m_Path));
        }

        [Test]
        public void ChangedOutside_OldStepsAreDropped()
        {
            var file = new ScriptFileView(m_Path);
            SetValue(file, "1", "2");
            var other = Text.Replace("add 1", "add 7");
            ChangeOutside(other);
            Assert.IsTrue(file.Refresh());

            SetValue(file, "7", "8");
            PerformUndo();
            Assert.AreEqual(other, File.ReadAllText(m_Path));

            // Шага до чужой правки больше нет
            PerformUndo();
            Assert.AreEqual(other, File.ReadAllText(m_Path));
        }

        [Test]
        public void Undo_InPlayMode_IsRefused()
        {
            var history = ScriptFileHistory.Get(m_Path);
            const string changed = "S:\n    end turn\n";
            Assert.IsNull(history.Write(Text, changed, "Edit"));
            var serialized = new SerializedObject(history);
            serialized.FindProperty("m_Text").stringValue = Text;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreEqual("Play", history.Apply("Play"));

            Assert.AreEqual(changed, File.ReadAllText(m_Path));
            Assert.IsNull(history.Apply(null), "the refused step is not repeated by the next undo");
            Assert.AreEqual(changed, File.ReadAllText(m_Path));
        }

        [Test]
        public void Undo_FileDeleted_IsNotCreated()
        {
            var file = new ScriptFileView(m_Path);
            SetValue(file, "1", "2");
            File.Delete(m_Path);

            LogAssert.Expect(LogType.Warning, new Regex("File not found"));
            PerformUndo();

            Assert.IsFalse(File.Exists(m_Path));
        }

#endregion


#region Window

        private IEnumerator Open(params ScriptFileView[] files)
        {
            var content = new VisualElement();
            foreach (var file in files)
                content.Add(file);

            m_Window = ControlsTestKit.OpenWindow(content);
            yield return ControlsTestKit.WaitFor(() => files.All(ControlsTestKit.IsLaidOut));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ClickNumber_Type_Enter_Writes()
        {
            var file = new ScriptFileView(m_Path);
            yield return Open(file);

            ControlsTestKit.Click(FindSegment(file, "1"));
            var field = file.Q<ScriptLiteralField>();
            Assert.IsNotNull(field);
            Assert.AreEqual("1", field.Input.value);

            field.Input.value = "x";
            Assert.IsNotNull(field.Submit());
            Assert.IsTrue(ControlsTestKit.HasError(field.Input));
            Assert.AreEqual(Text, File.ReadAllText(m_Path));

            field.Input.value = "12";
            Assert.IsNull(field.Submit());

            Assert.AreEqual(Text.Replace("add 1", "add 12"), File.ReadAllText(m_Path));
            Assert.IsNull(file.Q<ScriptLiteralField>());
            Assert.AreEqual("add 12 to turns left", file.View.Selected.Text);
        }

        [UnityTest]
        public IEnumerator ClickAway_WritesInput()
        {
            var file = new ScriptFileView(m_Path);
            yield return Open(file);
            ControlsTestKit.Click(FindSegment(file, "1"));
            file.Q<ScriptLiteralField>().Input.value = "4";
            yield return null;

            file.Q<ScriptLiteralField>().Input.Blur();
            yield return null;

            Assert.AreEqual(Text.Replace("add 1", "add 4"), File.ReadAllText(m_Path));
        }

        [UnityTest]
        public IEnumerator ClosedInspector_InputIsWritten_UndoStillWorks()
        {
            var file = new ScriptFileView(m_Path);
            yield return Open(file);
            SetValue(file, "1", "2");
            yield return null;
            ControlsTestKit.Click(FindSegment(file, "2"));
            file.Q<ScriptLiteralField>().Input.value = "9";

            m_Window.Close();
            m_Window = null;
            yield return null;
            Assert.AreEqual(Text.Replace("add 1", "add 9"), File.ReadAllText(m_Path));

            PerformUndo();
            PerformUndo();
            Assert.AreEqual(Text, File.ReadAllText(m_Path));
        }

        [UnityTest]
        public IEnumerator ClickWords_OpensList_ClosedWhenRedrawn()
        {
            var file = new ScriptFileView(m_Path);
            yield return Open(file);

            // Без ожидания кадра: список сам закрывается, если окно теряет фокус
            ControlsTestKit.Click(FindSegment(file, "hero"));
            Assert.AreEqual("reveal hero", file.View.Selected?.Text);
            Assert.AreEqual(1, Resources.FindObjectsOfTypeAll<SearchPopup>().Length);

            ChangeOutside("S:\n    flip [hero]\n");
            Assert.IsTrue(file.Refresh());

            Assert.IsEmpty(Resources.FindObjectsOfTypeAll<SearchPopup>());
        }

        [UnityTest]
        public IEnumerator TwoInspectors_ShowTheSame()
        {
            var a = new ScriptFileView(m_Path);
            var b = new ScriptFileView(m_Path);
            yield return Open(a, b);

            Assert.IsTrue(SetValue(a, "1", "2"));

            Assert.AreEqual(a.View.Document.Text, b.View.Document.Text);
            Assert.AreEqual(a.View.Selected.Path, b.View.Selected.Path);
            Assert.IsTrue(SetValue(b, "2", "3"));
            Assert.AreEqual(Text.Replace("add 1", "add 3"), a.View.Document.Text);
            PerformUndo();
            Assert.AreEqual(Text.Replace("add 1", "add 2"), a.View.Document.Text);
            Assert.AreEqual(Text.Replace("add 1", "add 2"), b.View.Document.Text);
        }

        [UnityTest]
        public IEnumerator Operand_AddedAndRemoved_ByButtons()
        {
            File.WriteAllText(m_Path, "S:\n    if [[chance 1%] or [chance 2%]]\n        end turn\n");
            var file = new ScriptFileView(m_Path);
            yield return Open(file);
            var word = FindSegment(file, "or");
            Assert.AreEqual(DisplayStyle.None, file.Q(className: "script-add").resolvedStyle.display);
            file.View.Select(word.GetFirstAncestorOfType<ScriptBlockView>().Block);
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex, file.Q(className: "script-add").resolvedStyle.display);

            file.View.RequestOperand(file.View.Selected);
            Assert.AreEqual("S:\n    if [[[chance 1%] or [chance 2%]] or []]\n        end turn\n", File.ReadAllText(m_Path));
            Assert.AreEqual("or", file.View.Selected.Text, "the list is still selected");

            var operand = FindSegment(file, "chance").GetFirstAncestorOfType<ScriptBlockView>().Block;
            file.View.Select(operand);
            file.View.RequestDelete(operand);
            Assert.AreEqual("S:\n    if [[chance 2%] or []]\n        end turn\n", File.ReadAllText(m_Path));
            Assert.AreEqual("or", file.View.Selected.Text);
        }

        [UnityTest]
        public IEnumerator ReadOnly_ClickOnlySelects()
        {
            var file = new ScriptFileView(m_Path);
            yield return Open(file);
            file.View.IsEditable = false;

            ControlsTestKit.Click(FindSegment(file, "1"));

            Assert.IsNull(file.Q<ScriptLiteralField>());
            Assert.AreEqual("add 1 to turns left", file.View.Selected.Text);
        }

        [UnityTest]
        public IEnumerator ReadOnly_ButtonsAreHidden()
        {
            File.WriteAllText(m_Path, "S:\n    if [[chance 1%] or [chance 2%]]\n        end turn\n");
            var file = new ScriptFileView(m_Path);
            yield return Open(file);
            var block = FindSegment(file, "or").GetFirstAncestorOfType<ScriptBlockView>();
            var remove = block.Rows[0].Q(className: "script-row__remove");
            var add = block.Q(className: "script-add");
            Assert.AreEqual(Visibility.Hidden, remove.resolvedStyle.visibility);

            file.View.Select(block.Block);
            yield return null;
            Assert.AreEqual(Visibility.Visible, remove.resolvedStyle.visibility);

            file.View.IsEditable = false;
            yield return null;
            Assert.AreEqual(Visibility.Hidden, remove.resolvedStyle.visibility);
            Assert.AreEqual(DisplayStyle.None, add.resolvedStyle.display);
        }

        [Test]
        public void Selection_SameLines_StaysOnEdited()
        {
            File.WriteAllText(m_Path, "S:\n    add 1 to turns left\n    add 2 to turns left\n    add 3 to turns left\n");
            var file = new ScriptFileView(m_Path);

            SetValue(file, "3", "1");

            Assert.AreEqual("S/2", file.View.Selected.Path);
        }

        [Test]
        public void Menu_ByPlace()
        {
            var buffer = EditorGUIUtility.systemCopyBuffer;
            try
            {
                EditorGUIUtility.systemCopyBuffer = "[active card]";
                File.WriteAllText(m_Path, "S:\n    if [chance 5%]\n        reveal [hero]\n");
                var file = new ScriptFileView(m_Path);

                Assert.That(
                    GetMenu(file, "chance"),
                    Is.EqualTo(new[] { "Copy", "Cut", "-Paste", "Delete", "Wrap in or", "Wrap in and" }));
                Assert.That(GetMenu(file, "hero"), Is.EqualTo(new[] { "Copy", "Cut", "Paste", "Delete" }));
                Assert.That(
                    GetMenu(file, "reveal"),
                    Is.EqualTo(new[]
                    {
                        "Copy",
                        "Cut",
                        "Paste",
                        "Duplicate",
                        "Delete",
                        "Insert below…",
                        "Name block…",
                        "Comment out",
                    }));
                file.View.IsEditable = false;
                Assert.That(GetMenu(file, "hero"), Is.EqualTo(new[] { "Copy", "-Cut", "-Paste", "-Delete" }));
                Assert.That(GetMenu(file, "reveal").Where(item => item[0] != '-'), Is.EqualTo(new[] { "Copy" }));
            }
            finally
            {
                EditorGUIUtility.systemCopyBuffer = buffer;
            }
        }

        [TestCase("AllowedMoves -> [bad thing]")]
        [TestCase("UnknownProp -> [x]")]
        public void Menu_BrokenProperty_OnlyDelete(string line)
        {
            var text = $"{line}\n\nS:\n    end turn\n";
            File.WriteAllText(m_Path, text);
            var file = new ScriptFileView(m_Path);
            Assert.IsTrue(file.View.Document.GetBlocks().First().IsBroken);

            Assert.That(GetMenu(file, line), Is.EqualTo(new[] { "Delete" }));
            Assert.AreEqual(text, File.ReadAllText(m_Path));
        }

        // Пункты меню; неактивные - с минусом
        private static string[] GetMenu(ScriptFileView file, string segment)
        {
            var menu = new DropdownMenu();
            file.View.FillMenu(menu, FindSegment(file, segment));
            menu.PrepareForDisplay(null);
            return menu.MenuItems()
                .OfType<DropdownMenuAction>()
                .Select(item => (item.status == DropdownMenuAction.Status.Disabled ? "-" : string.Empty) + item.name)
                .ToArray();
        }

#endregion
    }
}
