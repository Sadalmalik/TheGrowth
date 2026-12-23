using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Scripting;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Заголовки блоков (/// текст) над командами, свойствами и секциями: разбор, ошибки, печать
    public sealed class ScriptTitleTests : ScriptLanguageTestBase
    {
        private const string Requirement =
            "it must be directly above a command, property or section at the same indentation";

        private static readonly string[] m_Titled =
        {
            "/// Setup",
            "Start:",
            "    /// Check of trust",
            "    if [$trust > 3]",
            "        /// Loud",
            "        log \"yes\" #a1b2c3",
            "    else",
            "        /// Quiet",
            "        log \"no\"",
            "    // comment",
            "    /// Together",
            "    parallel",
            "        log \"a\"",
            "",
            "End:",
            "    return",
        };

        private ScriptError ParseSingleError(params string[] lines)
        {
            var errors = ParseErrors(Lines(lines));
            Assert.AreEqual(1, errors.Length, string.Join("\n", errors));
            return errors[0];
        }

        private void AssertTitleError(int line, int column, string problem, params string[] lines)
        {
            var error = ParseSingleError(lines);
            Assert.AreEqual(line, error.Line);
            Assert.AreEqual(column, error.Column);
            Assert.AreEqual($"block title {problem}: {Requirement}", error.Message);
        }

#region Parsing

        [Test]
        public void Titles_OnSectionsAndCommands()
        {
            var file = ParseOk(Lines(m_Titled));

            var start = file.Sections[0];
            Assert.AreEqual("Setup", start.Title);
            Assert.IsNull(file.Sections[1].Title);

            var branch = (Branch)start.Commands[0];
            Assert.AreEqual("Check of trust", branch.Title);
            Assert.AreEqual(4, branch.Location.Line, "the location is the line of the command, not of the title");
            Assert.AreEqual("Loud", branch.OnTrue[0].Title);
            Assert.AreEqual("a1b2c3", branch.OnTrue[0].LineId);
            Assert.AreEqual("Quiet", branch.OnFalse[0].Title);
            Assert.IsNull(start.Commands[1].Title);
            Assert.AreEqual("Together", start.Commands[2].Title);
            Assert.IsNull(((Parallel)start.Commands[2]).Commands[0].Title);
        }

        [Test]
        public void Title_OnProperty()
        {
            var registry = ScriptRegistry.Build(
                ScriptLanguageTypes.All().Concat(new[] { typeof(TestBagLanguage), typeof(BagEvaluator) }));
            var text = Lines("/// Three apples", "Bag -> [bag of 3]", "", "/// First", "S:", "    return");

            var result = new ScriptParser(registry).Parse("test", ScriptFileKind.Script, text);

            Assert.IsFalse(result.HasErrors, result.ToString());
            Assert.AreEqual("Three apples", result.File.Properties[0].Title);
            Assert.AreEqual(2, result.File.Properties[0].Location.Line);
            Assert.AreEqual("First", result.File.Sections[0].Title);
            Assert.AreEqual(text, new ScriptPrinter(registry).Print(result.File));
        }

        [Test]
        public void Title_InDialog()
        {
            var file = ParseOk(Lines("S:", "    /// Greeting", "    Lucia: Hi"), ScriptFileKind.Dialog);

            Assert.AreEqual("Greeting", file.Sections[0].Commands[0].Title);
        }

        [Test]
        public void Title_DoesNotShiftCommands()
        {
            var plainLines = m_Titled.Where(line => !line.Contains("///")).ToArray();
            var plain = ParseOk(Lines(plainLines));
            var titled = ParseOk(Lines(m_Titled));

            var plainCommands = plain.Sections[0].Commands;
            var titledCommands = titled.Sections[0].Commands;
            Assert.That(
                titledCommands.Select(command => command.GetType()),
                Is.EqualTo(plainCommands.Select(command => command.GetType())));
            Assert.AreEqual(1, ((Branch)titledCommands[0]).OnTrue.Count);
            Assert.AreEqual(1, ((Branch)titledCommands[0]).OnFalse.Count);
        }

        [Test]
        public void Title_BlankLinesAndSpacesIgnored()
        {
            var file = ParseOk("///   Setup  \n\nS:\n    ///Text\n\n    return\n");

            Assert.AreEqual("Setup", file.Sections[0].Title);
            Assert.AreEqual("Text", file.Sections[0].Commands[0].Title);
        }

#endregion


#region Errors

        [Test]
        public void Title_NothingBelow_IsError()
        {
            AssertTitleError(3, 5, "at the end of the file", "S:", "    return", "    /// Lost");
            AssertTitleError(3, 1, "at the end of the file", "S:", "    return", "/// Lost");
            AssertTitleError(3, 5, "at the end of a block", "S:", "    return", "    /// Lost", "End:", "    return");
            AssertTitleError(3, 9, "at the end of a block", "S:", "    parallel", "        /// Lost", "    return");
        }

        [Test]
        public void Title_SmallerIndentationThanNextLine_IsError()
        {
            AssertTitleError(2, 1, "with a smaller indentation than the next line", "S:", "/// Lost", "    return");
        }

        [Test]
        public void Title_AboveCommentOrTitle_IsError()
        {
            AssertTitleError(2, 5, "above a comment", "S:", "    /// Lost", "    // comment", "    return");
            AssertTitleError(2, 5, "above another block title", "S:", "    /// Lost", "    /// Kept", "    return");
        }

        [Test]
        public void Title_AboveContinuation_IsError()
        {
            AssertTitleError(
                4,
                5,
                "above 'else'",
                "S:",
                "    if [flag true]",
                "        return",
                "    /// Lost",
                "    else",
                "        return");
        }

        [Test]
        public void Title_AboveContinuationOfFailedCommand_IsError()
        {
            var errors = ParseErrors(
                Lines("S:", "    if [flag maybe]", "        return", "    /// Lost", "    else", "        return"));

            var errorLines = errors.Select(error => error.Line);
            Assert.That(errorLines, Is.EqualTo(new[] { 2, 4 }), string.Join("\n", errors));
        }

        [Test]
        public void Title_Empty_IsError()
        {
            var error = ParseSingleError("S:", "    ///   ", "    return");

            Assert.AreEqual(2, error.Line);
            Assert.AreEqual("empty block title: expected text after '///'", error.Message);
        }

        [Test]
        public void Title_OutsideSection_IsError()
        {
            var error = ParseSingleError("    /// Lost", "S:", "    return");

            Assert.AreEqual(1, error.Line);
            StringAssert.StartsWith("command outside of a section", error.Message);
        }

        [Test]
        public void Comment_AtZeroIndentation_IsStillError()
        {
            var error = ParseSingleError("// comment", "S:", "    return");

            Assert.AreEqual(1, error.Line);
            StringAssert.StartsWith("comment at zero indentation", error.Message);
        }

#endregion


#region Printing

        [Test]
        public void RoundTrip_Titles()
        {
            AssertRoundTrip(Lines(m_Titled));
            AssertRoundTrip(Lines("S:", "    /// /// \"quoted\" [brackets] #a1b2c3", "    return"));
        }

        [Test]
        public void Print_CommentWithTitle_Throws()
        {
            var comment = new Comment { Text = " text", Title = "Title" };

            Assert.Throws<ArgumentException>(() => Printer.PrintCommand(comment));
            Assert.Throws<ArgumentException>(
                () => Printer.PrintCommand(new Parallel { Commands = new List<Command> { comment } }));
        }

        [Test]
        public void Print_TitleInOneLine_EmptyTitleOmitted()
        {
            Assert.AreEqual(
                Lines("/// first second", "return"),
                Printer.PrintCommand(new Return { Title = " first\r\nsecond " }));
            Assert.AreEqual(Lines("return"), Printer.PrintCommand(new Return { Title = " " }));
        }

        [Test]
        public void Print_ContentScripts_KeepTitles_AllowedMovesTitled()
        {
            var editing = ScriptEditing.ForProject(out string registryError);
            Assert.IsNull(registryError);
            Assert.IsNull(editing.WriteBlocker);

            var paths = Directory.GetFiles(
                $"{ContentRegistryBuilder.ContentRoot}/Content",
                $"*{ScriptSyntax.ScriptExtension}",
                SearchOption.AllDirectories);
            var cards = 0;
            foreach (var path in paths)
            {
                var text = File.ReadAllText(path);
                var result = editing.Process(ScriptParser.GetFileId(path), ScriptFileKind.Script, text);

                Assert.IsTrue(result.IsValid, string.Join("\n", result.Errors));
                var titles = GetTitles(text);
                Assert.That(GetTitles(result.Text), Is.EqualTo(titles), path);

                var lines = result.Text.Split('\n');
                var moves = Array.FindIndex(lines, line => line.StartsWith("AllowedMoves ->", StringComparison.Ordinal));
                if (moves < 0)
                    continue;

                Assert.IsTrue(moves > 0 && ScriptSyntax.IsTitle(lines[moves - 1]), $"{path}: AllowedMoves has no title");
                cards++;
            }

            Assert.Greater(cards, 0, "content has cards with AllowedMoves");
        }

        private static string[] GetTitles(string text)
        {
            return text
                .Split('\n')
                .Select(line => line.Trim())
                .Where(ScriptSyntax.IsTitle)
                .ToArray();
        }

        [TestCase("/", "// /")]
        [TestCase("/ text", "// / text")]
        [TestCase("// text", "// // text")]
        [TestCase(" /text", "// /text")]
        public void Print_CommentStartingWithSlash_StaysComment(string comment, string expected)
        {
            var section = new ScriptSection("S", new Command[] { new Comment { Text = comment }, new Return() });

            var text = Printer.Print(new ScriptFile("test", new[] { section }));

            Assert.AreEqual(Lines("S:", $"    {expected}", "    return"), text);
            var commands = ParseOk(text).Sections[0].Commands;
            Assert.AreEqual(expected, $"//{((Comment)commands[0]).Text}");
            Assert.IsNull(commands[1].Title);
            AssertRoundTrip(text);
        }

#endregion
    }
}
