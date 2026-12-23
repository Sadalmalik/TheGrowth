using System;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Scripting;

namespace TheGrowth.Tests.EditMode.Scripting
{
    /// <summary>
    /// Неразобранные строки (<see cref="BrokenCommand"/>): место в дереве, исходный текст, ошибки; печать без потерь; ошибки
    /// структуры файла отдельно от ошибок строк.
    /// </summary>
    public sealed class ScriptBrokenLineTests : ScriptLanguageTestBase
    {
        private Command[] ParseCommands(params string[] lines)
        {
            var text = Lines(lines.Prepend("S:").ToArray());
            var result = Parse(text);
            Assert.IsTrue(result.HasErrors);
            Assert.IsFalse(result.IsLoadable);
            Assert.IsTrue(result.IsWritable, result.ToString());
            return result.File.Sections[0].Commands.ToArray();
        }

        // Печать и повторный разбор с печатью: текст expected, те же ошибки строк
        private void AssertPrinted(string expected, string text)
        {
            var result = Parse(text);
            Assert.IsTrue(result.IsWritable, result.ToString());

            var printed = Printer.Print(result.File);
            var again = Parse(printed);

            Assert.AreEqual(expected, printed);
            Assert.AreEqual(printed, Printer.Print(again.File), "print(parse(print)) differs");
            Assert.That(again.Errors.Select(error => error.Message), Is.EqualTo(result.Errors.Select(error => error.Message)));
        }

#region Tree

        [Test]
        public void Broken_OnItsPlace_WithTextTitleAndError()
        {
            var commands = ParseCommands("    mark \"a\"", "    /// Title", "    jump  End #abc123", "    mark \"b\"");

            Assert.AreEqual(3, commands.Length);
            var broken = (BrokenCommand)commands[1];
            Assert.AreEqual("jump  End #abc123", broken.Text);
            Assert.AreEqual("Title", broken.Title);
            Assert.AreEqual(4, broken.Location.Line);
            Assert.AreEqual("test:4:5: unknown command 'jump'", broken.Errors.Single().ToString());
        }

        [Test]
        public void Broken_InsideBlock_OuterCommandIsParsed()
        {
            var branch = (Branch)ParseCommands("    if [flag true]", "        give 1 pear", "        mark \"a\"").Single();

            Assert.AreEqual("give 1 pear", ((BrokenCommand)branch.OnTrue[0]).Text);
            Assert.IsInstanceOf<ScriptMark>(branch.OnTrue[1]);
        }

        [Test]
        public void Broken_NestedLinesAndContinuation_StayWithIt()
        {
            var commands = ParseCommands(
                "    if [flag true",
                "      // comment",
                "",
                "      /// Title",
                "      mark   \"a\" #abc123",
                "    else",
                "      jump",
                "    mark \"b\"");

            Assert.AreEqual(2, commands.Length);
            var broken = (BrokenCommand)commands[0];
            Assert.AreEqual("if [flag true\n  // comment\n\n  /// Title\n  mark   \"a\" #abc123\nelse\n  jump", broken.Text);
            Assert.That(broken.Errors.Select(error => error.Line), Is.EqualTo(new[] { 2, 8 }));
        }

        [TestCase("if [flag true]\n    mark \"a\"\nelse now\n    mark \"b\"")]
        [TestCase("if [flag true]\n    mark \"a\"\nelse #abc123\n    mark \"b\"")]
        [TestCase("repeat\n    mark \"a\"")]
        [TestCase("mark \"a\"\n    mark \"b\"")]
        [TestCase("// comment\n    mark \"b\"")]
        [TestCase("else\n    mark \"a\"")]
        [TestCase("Lucia: text")]
        public void Broken_WholeCommand(string text)
        {
            var lines = text.Split('\n').Append("mark \"last\"").Select(line => $"    {line}");
            var commands = ParseCommands(lines.ToArray());

            Assert.AreEqual(2, commands.Length);
            Assert.AreEqual(text, ((BrokenCommand)commands[0]).Text);
            Assert.IsInstanceOf<ScriptMark>(commands[1]);
        }

        [Test]
        public void Broken_CannotBeExecuted()
        {
            var broken = new BrokenCommand("jump", Array.Empty<ScriptError>());

            Assert.Throws<InvalidOperationException>(() => broken.Execute(null));
        }

#endregion


#region Printing

        [Test]
        public void Print_OnlyCommonIndentationChanges()
        {
            AssertPrinted(
                Lines("S:", "    parallel", "        jump  [x", "          mark   5  ", "        mark \"a\""),
                Lines("S:", "  parallel", "    jump  [x", "      mark   5  ", "    mark   \"a\""));
        }

        [Test]
        public void Print_BrokenElseAfterEmptyElse_IsNotAttachedToIf()
        {
            var text = Lines("S:", "    if [flag true]", "        mark \"a\"", "    else", "    else", "        mark \"b\"");

            AssertPrinted(text, text);
        }

        [Test]
        public void Print_BrokenContinuationAfterLastOne_NothingAdded()
        {
            var text = Lines(
                "S:",
                "    attempt",
                "        mark \"a\"",
                "    finally",
                "        mark \"b\"",
                "    otherwise",
                "        mark \"c\"");

            AssertPrinted(text, text);
        }

        [Test]
        public void Print_AnyLineBroken_NothingLost()
        {
            var lines = new[]
            {
                "S:",
                "    /// Title",
                "    if [flag true]",
                "        // comment",
                "        parallel",
                "            mark \"a\" #abc123",
                "            /// Nested",
                "            give 1 apple",
                "    else",
                "        goto T",
                "    repeat",
                "        mark \"b\"",
                "    until [any of [flag true], [flag false]]",
                "    attempt",
                "        return",
                "    finally",
                "        log \"c\"",
                "",
                "T:",
                "    wait 1s",
            };
            AssertRoundTrip(Lines(lines));

            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length == 0 || lines[i].EndsWith(":", StringComparison.Ordinal))
                    continue;

                var broken = lines.ToArray();
                broken[i] += " ] ?";

                AssertPrinted(Lines(broken), Lines(broken));
            }
        }

#endregion


#region Structure errors

        [TestCase("S:\n\tmark \"a\"")]
        [TestCase("S:\n    mark \"a\"\nmark \"b\"")]
        [TestCase("S:\n    mark \"a\"\nBad name:")]
        [TestCase("S:\n    mark \"a\"\n// comment")]
        [TestCase("    mark \"a\"\nS:")]
        [TestCase("S:\n    mark \"a\"\nS:")]
        [TestCase("S:\n        mark \"a\"\n    mark \"b\"")]
        [TestCase("S:\n    parallel\n        mark \"a\"\n      mark \"b\"")]
        public void Structure_ErrorKind_NotWritable(string text)
        {
            var result = Parse(text);

            Assert.AreEqual(ScriptErrorKind.Structure, result.Errors.Single().Kind);
            Assert.IsFalse(result.IsWritable);
            Assert.IsFalse(result.IsLoadable);
        }

        // Строка с ошибкой структуры внутри сломанной команды, в том числе короче ее отступа
        [TestCase("S:\n    jump\nx\n        mark \"a\"")]
        [TestCase("S:\n    jump\n//\n        mark \"a\"")]
        [TestCase("S:\n        if [flag true\n            mark \"a\"\n\telse\n            mark \"b\"")]
        [TestCase("S:\n        jump\n    /// T\n            mark \"a\"")]
        public void Structure_InsideBrokenCommand_BothKinds(string text)
        {
            var result = Parse(text);

            Assert.That(
                result.Errors.Select(error => error.Kind).Distinct(),
                Is.EquivalentTo(new[] { ScriptErrorKind.Line, ScriptErrorKind.Structure }));
            Assert.IsFalse(result.IsWritable);
            Assert.IsInstanceOf<BrokenCommand>(result.File.Sections[0].Commands[0]);
        }

#endregion
    }
}
