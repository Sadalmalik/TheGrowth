using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Scripting;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Правки строк (ScriptCommandEditing, ScriptSectionEditing, операнды) без окна: текст до и после
    public sealed class ScriptCommandEditingTests
    {
        private const ScriptFileKind Kind = ScriptFileKind.Script;

        // Все, что нельзя потерять: заголовок, ID строки, комментарии, вложенные блоки, else, неразобранные строки
        private const string Full =
            "S:\n"
            + "    // first\n"
            + "    /// Title\n"
            + "    if [chance 5%] #abc123\n"
            + "        // inner\n"
            + "        reveal [hero] #def456\n"
            + "        broken   line [x\n"
            + "            // child\n"
            + "    else\n"
            + "        /// Inner title\n"
            + "        parallel\n"
            + "            end turn\n"
            + "    end turn\n"
            + "\n"
            + "T:\n"
            + "    autosave\n";

        private static ScriptProjectLanguage Language => ScriptViewTestKit.Language;

        private static ScriptCommandEditing Editing => new ScriptCommandEditing(Language, Kind);

        private static ScriptDocument Open(string text)
        {
            var document = ScriptViewTestKit.Create(text);
            Assert.IsNull(document.Blocker);
            return document;
        }

        private static ScriptBlock Find(ScriptDocument document, string path)
        {
            var block = document.GetBlocks().FirstOrDefault(item => item.Path == path);
            Assert.IsNotNull(block, $"'{path}' in:\n{string.Join("\n", document.GetBlocks())}");
            return block;
        }

        // Список команд: путь команды и имя параметра или имя секции
        private static ScriptPlace FindList(ScriptDocument document, string path)
        {
            var section = document.Sections.FirstOrDefault(item => item.Key == path);
            if (section != null)
                return section.Group.Place;

            var slash = path.LastIndexOf('/');
            var block = Find(document, path.Substring(0, slash));
            var groups = block.Rows.SelectMany(row => row.Groups).Select(group => group.Place);
            return groups
                .Concat(block.MissingLines.Select(line => line.Place))
                .First(place => place.Param.Name == path.Substring(slash + 1));
        }

        // Печать с той же проверкой, что при записи файла
        private static string Print(ScriptEdit edit)
        {
            return Print(edit.File);
        }

        private static string Print(ScriptFile file)
        {
            var printed = new ScriptEditing(Language).Print(file, Kind);
            Assert.IsTrue(printed.IsValid, string.Join("\n", printed.Errors));
            return printed.Text;
        }

        private static string GetSelected(ScriptEdit edit)
        {
            return ScriptDocument.FromTree(Language, edit.File).FindBlock(edit)?.Path;
        }

        private static ScriptEdit Move(string text, string path, string list, int index)
        {
            var document = Open(text);
            return Editing.Move(document.File, Find(document, path).Place, FindList(document, list), index);
        }

        private static IReadOnlyList<Command> Parse(string text)
        {
            bool isParsed = Language.Parser.TryParseCommands(Kind, text, out IReadOnlyList<Command> commands, out string error);
            Assert.IsTrue(isParsed, error);
            return commands;
        }

        private static string[] Sort(string text)
        {
            return text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).OrderBy(line => line).ToArray();
        }

#region Moving

        [Test]
        public void Move_WithinList()
        {
            const string text = "S:\n    end turn\n    // note\n    autosave\n";

            Assert.AreEqual("S:\n    // note\n    autosave\n    end turn\n", Print(Move(text, "S/0", "S", 3)));
            Assert.AreEqual("S:\n    autosave\n    end turn\n    // note\n", Print(Move(text, "S/2", "S", 0)));
            Assert.AreEqual(text, Print(Move(text, "S/1", "S", 1)));
            Assert.AreEqual(text, Print(Move(text, "S/1", "S", 2)));
        }

        [Test]
        public void Move_Block_WithTitleIdCommentsElseAndBroken()
        {
            var edit = Move(Full, "S/1", "T", 0);

            const string expected =
                "S:\n"
                + "    // first\n"
                + "    end turn\n"
                + "\n"
                + "T:\n"
                + "    /// Title\n"
                + "    if [chance 5%] #abc123\n"
                + "        // inner\n"
                + "        reveal [hero] #def456\n"
                + "        broken   line [x\n"
                + "            // child\n"
                + "    else\n"
                + "        /// Inner title\n"
                + "        parallel\n"
                + "            end turn\n"
                + "    autosave\n";
            Assert.AreEqual(expected, Print(edit));
            Assert.AreEqual("T/0", GetSelected(edit));
        }

        [Test]
        public void Move_IntoBlock_OfNextCommand()
        {
            const string text = "S:\n    end turn\n    if []\n        autosave\n";

            var edit = Move(text, "S/0", "S/1/OnTrue", 1);

            Assert.AreEqual("S:\n    if []\n        autosave\n        end turn\n", Print(edit));
            Assert.AreEqual("S/0/OnTrue/1", GetSelected(edit));
        }

        [Test]
        public void Move_OutOfBlock_AndBetweenBranches()
        {
            const string text = "S:\n    if []\n        autosave\n        end turn\n    else\n        reveal [hero]\n";

            Assert.AreEqual(
                "S:\n    autosave\n    if []\n        end turn\n    else\n        reveal [hero]\n",
                Print(Move(text, "S/0/OnTrue/0", "S", 0)));
            Assert.AreEqual(
                "S:\n    if []\n        end turn\n    else\n        reveal [hero]\n        autosave\n",
                Print(Move(text, "S/0/OnTrue/0", "S/0/OnFalse", 1)));
            Assert.AreEqual(
                "S:\n    if []\n        autosave\n        end turn\n        reveal [hero]\n",
                Print(Move(text, "S/0/OnFalse/0", "S/0/OnTrue", 2)),
                "the last command of else is moved: else is gone");
        }

        [Test]
        public void Move_InsideItself_IsRefused()
        {
            var document = Open(Full);
            var place = Find(document, "S/1").Place;
            foreach (var list in new[] { "S/1/OnTrue", "S/1/OnFalse", "S/1/OnFalse/0/Commands" })
            {
                var target = FindList(document, list);
                Assert.IsFalse(ScriptCommandEditing.CanMove(place, target), list);
                Assert.Throws<ArgumentException>(() => Editing.Move(document.File, place, target, 0));
            }

            Assert.IsTrue(ScriptCommandEditing.CanMove(place, FindList(document, "S")));
        }

        [Test]
        public void Move_Broken_TextIsTheSame()
        {
            Assert.AreEqual(
                "S:\n    autosave\n\nT:\n    // a\n    jump   [x #abc123\n        // child\n",
                Print(Move("S:\n    jump   [x #abc123\n        // child\n    autosave\n\nT:\n    // a\n", "S/0", "T", 1)));
        }

        // Место другого дерева: список, до которого не дошли, не теряется молча
        [Test]
        public void Move_ForeignPlace_Throws()
        {
            var document = Open(Full);
            var other = Open(Full);

            Assert.Throws<ArgumentException>(
                () => Editing.Move(document.File, Find(document, "S/0").Place, FindList(other, "T"), 0));
        }

        // Сломанный else не должен стать веткой чужого if
        [Test]
        public void Move_BrokenElse_StaysApart()
        {
            const string text = "S:\n    if []\n        end turn\n    // note\n    else\n        autosave\n";

            var printed = Print(Move(text, "S/1", "S", 0));

            Assert.AreEqual("S:\n    // note\n    if []\n        end turn\n    else\n    else\n        autosave\n", printed);
        }

#endregion


#region Adding and deleting

        [Test]
        public void Delete_SelectsNeighbour()
        {
            const string text = "S:\n    if []\n        // a\n        end turn\n    autosave\n";
            var document = Open(text);

            var edit = Editing.Delete(document.File, Find(document, "S/0/OnTrue/0").Place);
            Assert.AreEqual("S:\n    if []\n        end turn\n    autosave\n", Print(edit));
            Assert.AreEqual("S/0/OnTrue/0", GetSelected(edit));

            edit = Editing.Delete(document.File, Find(document, "S/1").Place);
            Assert.AreEqual("S/0", GetSelected(edit));

            document = Open("S:\n    if []\n        end turn\n");
            edit = Editing.Delete(document.File, Find(document, "S/0/OnTrue/0").Place);
            Assert.AreEqual("S:\n    if []\n", Print(edit));
            Assert.AreEqual("S/0", GetSelected(edit));

            edit = Editing.Delete(document.File, Find(document, "S/0").Place);
            Assert.AreEqual("S:\n", Print(edit));
            Assert.IsNull(GetSelected(edit));
        }

        [Test]
        public void Delete_Broken_OthersAreKept()
        {
            var document = Open(Full);

            var printed = Print(Editing.Delete(document.File, Find(document, "S/1/OnTrue/2").Place));

            Assert.AreEqual(Full.Replace("        broken   line [x\n            // child\n", string.Empty), printed);
        }

        [Test]
        public void Duplicate_CopyHasNoLineIds()
        {
            const string block =
                "    /// Title\n    if [] #abc123\n        reveal [hero] #def456\n        jump   [x #aaa111\n        // reveal [hero] #bbb222\n";
            var document = Open("S:\n" + block);

            var edit = Editing.Duplicate(document.File, Find(document, "S/0").Place);

            var copy = block.Replace(" #abc123", "").Replace(" #def456", "").Replace(" #aaa111", "");
            Assert.AreEqual("S:\n" + block + copy, Print(edit));
            Assert.AreEqual("S/1", GetSelected(edit));
        }

        [Test]
        public void Else_AddedWithCommand()
        {
            var document = Open("S:\n    /// Title\n    if [] #abc123\n        end turn\n");
            Assert.AreEqual("else", Find(document, "S/0").MissingLines.Single().Text);
            var template = Language.Parser.Registry.Commands.First(item => item.Type == typeof(Branch));

            var edit = Editing.Create(document.File, FindList(document, "S/0/OnFalse"), 0, template);

            Assert.AreEqual(
                "S:\n    /// Title\n    if [] #abc123\n        end turn\n    else\n        if []\n",
                Print(edit));
            Assert.AreEqual("S/0/OnFalse/0", GetSelected(edit));
            Assert.IsEmpty(ScriptDocument.FromTree(Language, edit.File).GetBlocks().First().MissingLines);
        }

        // Любую команду каталога можно добавить в пустую секцию, и текст читается обратно той же командой
        [Test]
        public void Create_EveryCommandOfCatalog()
        {
            var items = ScriptTemplateItems.CreateCommands(Language.Parser.Registry, Kind);
            Assert.IsNotEmpty(items);
            foreach (var template in items.Select(item => (ScriptTemplate)item.Value))
            {
                var document = Open("S:\n");
                var printed = Print(Editing.Create(document.File, FindList(document, "S"), 0, template));
                var command = Open(printed).File.Sections[0].Commands.Single();
                Assert.AreEqual(template, Language.Parser.Registry.ChooseTemplate(command), printed);
            }
        }

        [Test]
        public void Catalog_ByKindOfFile_InOrderOfCategories()
        {
            var registry = ScriptRegistry.Build(ScriptLanguageTypes.All());
            foreach (var kind in new[] { ScriptFileKind.Script, ScriptFileKind.Dialog })
            {
                var templates = ScriptTemplateItems.CreateCommands(registry, kind).Select(item => item.Value).ToList();
                var expected = registry.Commands.Where(template => ScriptSyntax.IsAllowed(template.Context, kind));
                Assert.That(templates, Is.EquivalentTo(expected));
                Assert.Less(templates.Count, registry.Commands.Count, "the test registry has commands of the other kind");
            }

            var groups = ScriptTemplateItems
                .CreateCommands(Language.Parser.Registry, Kind)
                .Select(item => item.Group)
                .Distinct()
                .ToList();
            Assert.That(groups, Is.EqualTo(ScriptCategory.Commands.Where(groups.Contains)));
        }

#endregion


#region Clipboard

        [Test]
        public void Print_ThenInsert_IntoDeeperBlock()
        {
            var document = Open(Full.Replace("        broken   line [x\n            // child\n", string.Empty));
            var text = Editing.Print(Find(document, "S/1").Place);
            StringAssert.StartsWith("/// Title\nif [chance 5%] #abc123\n    // inner\n", text);

            var target = Open("T:\n    if []\n        end turn\n");
            var edit = Editing.Insert(target.File, FindList(target, "T/0/OnTrue"), 1, Parse(text));

            var inserted = string.Concat(text.TrimEnd('\n').Split('\n').Select(line => $"        {line}\n"));
            Assert.AreEqual("T:\n    if []\n        end turn\n" + inserted, Print(edit));
            Assert.AreEqual("T/0/OnTrue/1", GetSelected(edit));
        }

        [TestCase("end turn\n// note\nautosave")]
        [TestCase("\r\n\r\n        end turn\r\n        // note\r\n\r\n        autosave  \r\n")]
        [TestCase("end turn\n        // note\n        autosave\n", Description = "copied from the middle of the first line")]
        public void Insert_TextOfExternalEditor(string text)
        {
            var document = Open("S:\n    reveal [hero]\n");

            var edit = Editing.Insert(document.File, FindList(document, "S"), 1, Parse(text));

            Assert.AreEqual("S:\n    reveal [hero]\n    end turn\n    // note\n    autosave\n", Print(edit));
            Assert.AreEqual("S/3", GetSelected(edit), "the next paste goes below");
        }

        [Test]
        public void Insert_BlockCopiedFromMiddle_KeepsElse()
        {
            var commands = Parse("if []\n            end turn\n        else\n            autosave\n");

            Assert.AreEqual(
                "if []\n    end turn\nelse\n    autosave\n",
                Language.Printer.PrintCommands(commands));
        }

        [TestCase("")]
        [TestCase("  \n\n")]
        [TestCase("some text")]
        [TestCase("end turn\nsome text")]
        [TestCase("\tend turn")]
        [TestCase("OnPlaced:\n    end turn")]
        [TestCase("else\n    end turn")]
        [TestCase("/// Title")]
        [TestCase("AllowedMoves -> []")]
        [TestCase("reveal [hero")]
        public void Parse_NotCommands_IsRefusedWithReason(string text)
        {
            Assert.IsFalse(Language.Parser.TryParseCommands(Kind, text, out IReadOnlyList<Command> commands, out string error));
            Assert.IsNull(commands);
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void Parse_Unset_IsAllowed_ErrorHasLine()
        {
            Assert.AreEqual(1, Parse("if []\n    reveal []").Count);
            Language.Parser.TryParseCommands(Kind, "end turn\nbad thing", out _, out string error);
            StringAssert.StartsWith("line 2: ", error);
        }

        // Номер - как в буфере: пустые строки тоже считаются; общий отступ и обрезанная первая строка номер не меняют
        [TestCase("end turn\n\n\nbad thing", 4)]
        [TestCase("\r\n\r\n    end turn\r\n   \r\n    bad thing\r\n", 5)]
        [TestCase("\nif []\n\n            bad thing", 4)]
        public void Parse_ErrorLine_IsLineOfText(string text, int line)
        {
            Assert.IsFalse(Language.Parser.TryParseCommands(Kind, text, out _, out string error));
            StringAssert.StartsWith($"line {line}: ", error);
        }

        // ID строки остается, если строки с ним в файле нет: вырезали и вставили
        [Test]
        public void Insert_LineId_KeptOnlyIfFree()
        {
            var document = Open("S:\n    end turn #abc123\n");

            var edit = Editing.Insert(
                document.File,
                FindList(document, "S"),
                1,
                Parse("end turn #abc123\nautosave #def456\nautosave #def456"));

            Assert.AreEqual("S:\n    end turn #abc123\n    end turn\n    autosave #def456\n    autosave\n", Print(edit));
        }

#endregion


#region Comments and titles

        [Test]
        public void CommentOut_LinePerLine_WithTitle()
        {
            var document = Open(Full);

            var edit = Editing.CommentOut(document.File, Find(document, "S/1").Place);

            const string expected =
                "S:\n"
                + "    // first\n"
                + "    // /// Title\n"
                + "    // if [chance 5%] #abc123\n"
                + "    //     // inner\n"
                + "    //     reveal [hero] #def456\n"
                + "    //     broken   line [x\n"
                + "    //         // child\n"
                + "    // else\n"
                + "    //     /// Inner title\n"
                + "    //     parallel\n"
                + "    //         end turn\n"
                + "    end turn\n"
                + "\n"
                + "T:\n"
                + "    autosave\n";
            Assert.AreEqual(expected, Print(edit));
            Assert.AreEqual("S/1", GetSelected(edit));
        }

        // Любая строка закомментированного блока возвращает его целиком
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        [TestCase(6)]
        public void Uncomment_AnyLine_ReturnsWholeBlock(int index)
        {
            const string text =
                "S:\n    // note\n    // /// Title\n    // if [] #abc123\n    //     // inner\n    //     end turn\n"
                + "    // else\n    //     autosave\n    // end turn\n    // tail\n";
            var document = Open(text);

            bool isParsed = Editing.TryUncomment(
                document.File,
                Find(document, $"S/{index}").Place,
                out ScriptEdit edit,
                out string error);

            Assert.IsTrue(isParsed, error);
            Assert.AreEqual(
                "S:\n    // note\n    /// Title\n    if [] #abc123\n        // inner\n        end turn\n    else\n"
                + "        autosave\n    // end turn\n    // tail\n",
                Print(edit));
            Assert.AreEqual("S/1", GetSelected(edit));
        }

        [TestCase("// just a note")]
        [TestCase("//")]
        [TestCase("// else")]
        [TestCase("// // end turn")]
        [TestCase("// /// Title")]
        [TestCase("// jump [x")]
        public void Uncomment_NotCommand_IsRefusedWithReason(string line)
        {
            var document = Open($"S:\n    {line}\n    end turn\n");

            Assert.IsFalse(
                Editing.TryUncomment(document.File, Find(document, "S/0").Place, out ScriptEdit edit, out string error));

            Assert.IsNull(edit);
            Assert.IsNotEmpty(error);
        }

        // Блок с неразобранной строкой не возвращается ни целиком, ни частью - с какой бы строки ни начали
        [Test]
        public void Uncomment_BlockWithBrokenLine_IsRefusedOnEveryLine()
        {
            var document = Open(Full);
            var commented = Open(Print(Editing.CommentOut(document.File, Find(document, "S/1").Place)));

            for (var i = 1; i <= 10; i++)
                AssertNotUncommented(commented, $"S/{i}");
        }

        private static void AssertNotUncommented(ScriptDocument document, string path)
        {
            bool isParsed = Editing.TryUncomment(
                document.File,
                Find(document, path).Place,
                out ScriptEdit edit,
                out string error);

            Assert.IsFalse(isParsed, $"{path} in:\n{document.Text}");
            Assert.IsNull(edit);
            Assert.IsNotEmpty(error);
        }

        // Пустые // автора внутри закомментированного блока его не обрывают
        [TestCase(0)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(6)]
        public void Uncomment_EmptyCommentsInside_ReturnsWholeBlock(int index)
        {
            var document = Open(
                "S:\n    // if []\n    //     end turn\n    //\n    //     autosave\n    //\n    // else\n"
                + "    //     hide [hero]\n    //\n    // autosave\n");

            bool isParsed = Editing.TryUncomment(
                document.File,
                Find(document, $"S/{index}").Place,
                out ScriptEdit edit,
                out string error);

            Assert.IsTrue(isParsed, error);
            Assert.AreEqual(
                "S:\n    if []\n        end turn\n        autosave\n    else\n        hide [hero]\n    //\n    // autosave\n",
                Print(edit));
        }

        [Test]
        public void Uncomment_WithoutSpace_AndPartOfBlock()
        {
            var document = Open("S:\n    //end turn\n    // broken [\n    //     autosave\n");

            Editing.TryUncomment(document.File, Find(document, "S/0").Place, out ScriptEdit edit, out _);
            Assert.AreEqual("S:\n    end turn\n    // broken [\n    //     autosave\n", Print(edit));

            Editing.TryUncomment(document.File, Find(document, "S/2").Place, out edit, out _);
            Assert.AreEqual("S:\n    //end turn\n    // broken [\n    autosave\n", Print(edit));
        }

        // "//x" пишут руками, "// x" - редактор: лишний пробел - не вложенность
        [TestCase("//if []|// end turn|// autosave", 1, "//if []|end turn|// autosave")]
        [TestCase("//if []|//    end turn|// autosave", 0, "if []|    end turn|// autosave")]
        [TestCase("//if []|//    end turn|// autosave", 1, "if []|    end turn|// autosave")]
        [TestCase("//if []|//    end turn|// autosave", 2, "//if []|//    end turn|autosave")]
        public void Uncomment_MixedSpaces_OneSpaceIsNotNested(string lines, int index, string expected)
        {
            var document = Open(ToSection(lines));

            bool isParsed = Editing.TryUncomment(
                document.File,
                Find(document, $"S/{index}").Place,
                out ScriptEdit edit,
                out string error);

            Assert.IsTrue(isParsed, error);
            Assert.AreEqual(ToSection(expected), Print(edit));
        }

        private static string ToSection(string lines)
        {
            return $"S:\n    {lines.Replace("|", "\n    ")}\n";
        }

        [Test]
        public void Title_SetChangedRemoved()
        {
            var document = Open("S:\n    if [] #abc123\n        jump [x\n");
            var edit = Editing.SetTitle(document.File, Find(document, "S/0").Place, "  New \n name ");
            Assert.AreEqual("S:\n    /// New   name\n    if [] #abc123\n        jump [x\n", Print(edit));
            Assert.AreEqual("S/0", GetSelected(edit));

            document = Open(Print(edit));
            edit = Editing.SetTitle(document.File, Find(document, "S/0").Place, " ");
            Assert.AreEqual("S:\n    if [] #abc123\n        jump [x\n", Print(edit));

            document = Open(Print(edit));
            edit = Editing.SetTitle(document.File, Find(document, "S/0/OnTrue/0").Place, "Broken");
            Assert.AreEqual("S:\n    if [] #abc123\n        /// Broken\n        jump [x\n", Print(edit));
        }

#endregion


#region Sections

        private static ScriptSectionEditing Sections => new ScriptSectionEditing(Language);

        [Test]
        public void Section_Added_TitledDeleted()
        {
            var document = Open("AllowedMoves -> []\n\nS:\n    end turn\n");

            var edit = Sections.AddSection(document.File, "OnStep");
            Assert.AreEqual("AllowedMoves -> []\n\nS:\n    end turn\n\nOnStep:\n", Print(edit));

            document = Open(Print(edit));
            Assert.AreEqual(
                "AllowedMoves -> []\n\n/// Name\nS:\n    end turn\n\nOnStep:\n",
                Print(Sections.SetTitle(document.File, document.Sections[1], "Name", null)));
            Assert.AreEqual(
                "/// Name\nAllowedMoves -> []\n\nS:\n    end turn\n\nOnStep:\n",
                Print(Sections.SetTitle(document.File, document.Sections[0], "Name", null)));
            Assert.AreEqual(
                "AllowedMoves -> []\n\nOnStep:\n",
                Print(Sections.Delete(document.File, document.Sections[1])));
            Assert.AreEqual("S:\n    end turn\n\nOnStep:\n", Print(Sections.Delete(document.File, document.Sections[0])));
        }

        [Test]
        public void Property_AddedUnset()
        {
            var edit = Sections.AddProperty(Open("S:\n    end turn\n").File, "SpawnSlot");

            Assert.AreEqual("SpawnSlot -> []\n\nS:\n    end turn\n", Print(edit));
            Assert.AreEqual("SpawnSlot ->/0", GetSelected(edit));
        }

        [Test]
        public void BrokenProperty_TitledAndDeleted()
        {
            var document = Open("AllowedMoves -> [bad   thing]\n\nS:\n    end turn\n");

            Assert.AreEqual(
                "/// Name\nAllowedMoves -> [bad   thing]\n\nS:\n    end turn\n",
                Print(Sections.SetTitle(document.File, document.Sections[0], "Name", null)));
            Assert.AreEqual("S:\n    end turn\n", Print(Sections.Delete(document.File, document.Sections[0])));
        }

        [TestCase("S", ExpectedResult = false)]
        [TestCase("", ExpectedResult = false)]
        [TestCase("a b", ExpectedResult = false)]
        [TestCase("1a", ExpectedResult = false)]
        [TestCase("Spend", ExpectedResult = true)]
        public bool Section_NameIsChecked(string name)
        {
            return ScriptSectionEditing.GetNameError(Open("S:\n").File, name) == null;
        }

        [Test]
        public void SectionItems_ByRole_AddedAreDisabled()
        {
            var file = Open("AllowedMoves -> []\n\nOnStep:\n").File;
            var registry = Language.Parser.Registry;

            var items = ScriptSectionItems.Create(registry, file, ScriptFileRole.Entity);
            Assert.That(items.Select(item => item.Group).Distinct(), Is.EqualTo(new[] { "Properties", "Hooks", "Other" }));
            Assert.That(
                items.Where(item => !item.IsEnabled).Select(item => item.Name),
                Is.EqualTo(new[] { "AllowedMoves", "OnStep" }));

            items = ScriptSectionItems.Create(registry, file, ScriptFileRole.GameEvents);
            Assert.That(items.Select(item => item.Group).Distinct(), Is.EqualTo(new[] { "Game events" }));

            items = ScriptSectionItems.Create(registry, file, ScriptFileRole.SceneObject);
            Assert.That(items.Select(item => item.Group).Distinct(), Is.EqualTo(new[] { "Hooks", "Game events", "Other" }));
            Assert.That(items.Where(item => item.Group == "Hooks").Select(item => item.Name), Is.EqualTo(new[] { "OnClicked" }));

            items = ScriptSectionItems.Create(registry, file, ScriptFileRole.Library);
            Assert.That(items.Select(item => item.Name), Is.EqualTo(new[] { "Section…" }));
        }

        [TestCase("Monster", ScriptFileKind.Script, ExpectedResult = ScriptFileRole.Entity)]
        [TestCase("Game", ScriptFileKind.Script, ExpectedResult = ScriptFileRole.GameEvents)]
        [TestCase("Cards", ScriptFileKind.Script, ExpectedResult = ScriptFileRole.Library)]
        [TestCase("Monster", ScriptFileKind.Dialog, ExpectedResult = ScriptFileRole.Library)]
        public ScriptFileRole SectionItems_RoleOfFile(string fileId, ScriptFileKind kind)
        {
            return ScriptFileRoleTool.GetRole(Language.Content.Assets, fileId, kind);
        }

        [Test]
        public void SectionItems_RoleOfSceneObjectFile()
        {
            var model = ScriptableObject.CreateInstance<EntityModel>();
            try
            {
                model.SetKind(EntityKind.SceneObject);
                model.SetScript("Stella");

                Assert.AreEqual(
                    ScriptFileRole.SceneObject,
                    ScriptFileRoleTool.GetRole(new ContentAsset[] { model }, "Stella", ScriptFileKind.Script));
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

#endregion


#region Operands

        // Скобки цепочки остаются, переставляются только операнды
        [TestCase("[[A or B] or C]", 0, 2, "[[B or C] or A]")]
        [TestCase("[[A or B] or C]", 2, 0, "[[C or A] or B]")]
        [TestCase("[A or [B or C]]", 1, 0, "[B or [A or C]]")]
        [TestCase("[[A or []] or [C and D]]", 2, 1, "[[A or [C and D]] or []]")]
        public void Operand_Moved(string before, int from, int to, string after)
        {
            var document = Open(CreateCondition(before));
            var block = Find(document, "S/0/Condition");

            var changed = new ScriptTreeEditing(Language).MoveOperand(document.File, block.Place, from, to);

            Assert.AreEqual(CreateCondition(after), Print(changed));
        }

        private static string CreateCondition(string text)
        {
            foreach (var (name, percent) in new[] { ("A", 1), ("B", 2), ("C", 3), ("D", 4) })
                text = text.Replace(name, $"[chance {percent}%]");

            return $"S:\n    if {text}\n        end turn\n";
        }

        [Test]
        public void Operand_Except_MovesWithLeftPart()
        {
            var document = Open("AllowedMoves -> [[[free slots] except [slot of [hero]]] or [slots tagged Exit]]\n");
            var block = Find(document, "AllowedMoves ->/0");

            var changed = new ScriptTreeEditing(Language).MoveOperand(document.File, block.Place, 0, 1);

            Assert.AreEqual("AllowedMoves -> [[slots tagged Exit] or [[free slots] except [slot of [hero]]]]\n", Print(changed));
        }

#endregion


#region Every command

        private static IEnumerable<string> GetTexts()
        {
            return ScriptViewTestKit.GetContentPaths().Select(File.ReadAllText).Append(Full);
        }

        private static IEnumerable<(ScriptDocument Document, string Text, ScriptBlock Block)> GetCommands()
        {
            foreach (var source in GetTexts())
            {
                var text = Language.Printer.Print(Open(source).File);
                var document = Open(text);
                foreach (var block in document.GetBlocks().Where(block => block.Command != null))
                    yield return (document, text, block);
            }
        }

        // Туда и обратно - в каждый список файла: ни одна строка не пропала
        [Test]
        public void EveryCommand_MovedToEveryListAndBack()
        {
            var count = 0;
            foreach (var (document, text, block) in GetCommands())
            {
                var lists = document.Sections.Where(section => section.Section != null).Select(section => section.Group)
                    .Concat(document.GetBlocks().SelectMany(item => item.Rows).SelectMany(row => row.Groups))
                    .Where(group => group.Kind == ScriptGroupKind.Commands)
                    .Select(group => group.Place)
                    .Where(list => ScriptCommandEditing.CanMove(block.Place, list));
                foreach (var list in lists)
                {
                    var edit = Editing.Move(document.File, block.Place, list, 0);
                    var moved = Print(edit);

                    // else исчезает вместе с последней командой
                    Assert.That(Sort(moved).Where(line => line != "else"), Is.EqualTo(Sort(text).Where(line => line != "else")));

                    var changed = ScriptDocument.FromTree(Language, edit.File);
                    var place = changed.FindBlock(edit).Place;
                    var origin = FindOrigin(changed, block);
                    var index = block.Place.Index.Value;
                    if (origin.Equals(place.GetList()) && index >= place.Index.Value)
                        index++;

                    Assert.AreEqual(text, Print(Editing.Move(edit.File, place, origin, index)), $"{block} -> {list.Param}");
                    count++;
                }
            }

            Assert.Greater(count, 100);
        }

        // Список, из которого унесли block, в новом дереве
        private static ScriptPlace FindOrigin(ScriptDocument changed, ScriptBlock block)
        {
            if (block.Parent == null)
                return changed.Sections.First(section => section.Key == block.Section.Key).Group.Place;

            var line = block.Parent.Command.Location.Line;
            var parent = changed.GetBlocks().First(item => item.Command?.Location.Line == line);
            return parent.Place.GetChild(block.Place.Param);
        }

        [Test]
        public void EveryCommand_CommentedAndBack()
        {
            foreach (var (document, text, block) in GetCommands())
            {
                var edit = Editing.CommentOut(document.File, block.Place);
                var commented = Open(Print(edit));

                // Комментарий и команда с неразобранной строкой обратно не возвращаются
                if (block.Command is Comment || block.GetBlocks().Any(item => item.IsBroken))
                {
                    var lines = block.IsBroken ? 1 : Editing.Print(block.Place).TrimEnd('\n').Split('\n').Length;
                    var list = block.Path.Substring(0, block.Path.LastIndexOf('/'));
                    for (var i = 0; i < lines; i++)
                        AssertNotUncommented(commented, $"{list}/{block.Place.Index + i}");

                    continue;
                }

                var place = Find(commented, block.Path).Place;

                Assert.IsTrue(Editing.TryUncomment(commented.File, place, out ScriptEdit back, out string error), error);
                Assert.AreEqual(text, Print(back), block.ToString());
            }
        }

        [Test]
        public void EveryCommand_DuplicatedAndCopyDeleted()
        {
            foreach (var (document, text, block) in GetCommands())
            {
                var edit = Editing.Duplicate(document.File, block.Place);
                var changed = Open(Print(edit));
                var copy = changed.FindBlock(ScriptDocument.FromTree(Language, edit.File).FindBlock(edit).Path);

                Assert.AreEqual(block.Text, copy.Text);
                Assert.AreEqual(text, Print(Editing.Delete(changed.File, copy.Place)), block.ToString());
            }
        }

        [Test]
        public void EveryCommand_CutAndPasted()
        {
            foreach (var (document, text, block) in GetCommands())
            {
                var copied = Editing.Print(block.Place);
                if (block.GetBlocks().Any(item => item.IsBroken))
                {
                    Assert.IsFalse(Language.Parser.TryParseCommands(Kind, copied, out _, out string error));
                    Assert.IsNotEmpty(error);
                    continue;
                }

                var edit = Editing.Delete(document.File, block.Place);
                var changed = ScriptDocument.FromTree(Language, edit.File);
                var list = FindOrigin(changed, block);

                var pasted = Editing.Insert(edit.File, list, block.Place.Index.Value, Parse(copied));

                Assert.AreEqual(text, Print(pasted), block.ToString());
            }
        }

#endregion
    }
}
