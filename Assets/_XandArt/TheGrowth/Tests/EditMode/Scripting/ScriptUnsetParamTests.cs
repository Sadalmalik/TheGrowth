using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Незаданные параметры ([]): разбор, вид ошибки, печать, значения нового узла
    public sealed class ScriptUnsetParamTests : ScriptLanguageTestBase
    {
        private static ScriptParam Param(ScriptNode node, string name)
        {
            Registry.TryGetTemplates(node.GetType(), out IReadOnlyList<ScriptTemplate> templates);
            return templates[0].Params.First(param => param.Name == name);
        }

        [Test]
        public void Unset_EveryKindOfParam_RoundTrip()
        {
            var text = Lines(
                "S:",
                "    /// Title",
                "    if []",
                "        log []",
                "    else",
                "        goto []",
                "    give [] []",
                "    speed []",
                "    wait []s",
                "    check [[] + 1]",
                "    if [[$x + []] > [sum of []]]",
                "        return",
                "    if [[] [] []]",
                "        return",
                "    if [any of []]",
                "        return",
                "    repeat",
                "        return",
                "    until []");
            var result = Parse(text);

            Assert.IsTrue(result.IsLoadable, result.ToString());
            Assert.That(result.Errors.Select(error => error.Kind), Is.All.EqualTo(ScriptErrorKind.UnsetParam));
            Assert.AreEqual(text, Printer.Print(result.File));
            foreach (var command in result.File.Sections[0].Commands)
                Assert.IsNotNull(command.UnsetParamError, command.Location.ToString());
        }

        [Test]
        public void Unset_ErrorWithLocationAndName_NodeKnowsParam()
        {
            var result = Parse(Lines("S:", "    give 1 []", "    check [[] + 1]"));

            Assert.That(result.Errors.Select(error => error.ToString()), Is.EqualTo(new[]
            {
                "test:2:12: 'give': parameter [Card] is not set",
                "test:3:12: 'plus': parameter [A] is not set",
            }));
            var commands = result.File.Sections[0].Commands;
            Assert.IsTrue(commands[0].IsUnset(Param(commands[0], "Card")));
            Assert.IsFalse(commands[0].IsUnset(Param(commands[0], "Count")));

            var check = (CheckCommand)commands[1];
            Assert.IsFalse(check.IsUnset(Param(check, "Value")), "the value is set, its own parameter is not");
            Assert.AreEqual("'plus': parameter [A] is not set", check.UnsetParamError);
        }

        [Test]
        public void Unset_InNestedCommand_DoesNotMarkOuter()
        {
            var result = Parse(Lines("S:", "    parallel", "        goto []", "        return"));

            var parallel = (Parallel)result.File.Sections[0].Commands[0];
            Assert.IsNull(parallel.UnsetParamError);
            Assert.IsNotNull(parallel.Commands[0].UnsetParamError);
            Assert.IsNull(parallel.Commands[1].UnsetParamError);
        }

        [Test]
        public void Unset_RestOfLine_IsText()
        {
            Assert.AreEqual("[]", ParseSingle<SayCommand>("say []").Text);
        }

        [Test]
        public void OtherErrors_FileNotLoadable()
        {
            Assert.IsFalse(Parse(Lines("S:", "    goto []", "    give 1 pear")).IsLoadable, "an unknown id");
            Assert.IsFalse(Parse(Lines("S:", "    goto [?]")).IsLoadable, "a value the printer could not write");
            Assert.IsFalse(Parse(Lines("S:", "    if [any of [flag true], []]")).IsLoadable, "an item of a list");
        }

        [Test]
        public void CreateNode_DefaultsFromAttributes_OthersUnset()
        {
            var registry = ScriptRegistry.Build(ScriptLanguageTypes.All().Append(typeof(DefaultsCommand)));
            registry.TryGetTemplates("defaults", out IReadOnlyList<ScriptTemplate> templates);

            var command = (Command)templates[0].CreateNode();

            var printer = new ScriptPrinter(registry);
            Assert.AreEqual("defaults 1.5 > \"text\" with []\n", printer.PrintCommand(command));
        }

        [Test]
        public void SetValue_AfterCreateNode_ClearsUnsetMark()
        {
            Registry.TryGetTemplates("give", out IReadOnlyList<ScriptTemplate> templates);
            var command = (Command)templates[0].CreateNode();
            Assert.AreEqual("give [] []\n", Printer.PrintCommand(command));

            command.SetValue(Param(command, "Count"), 3);

            Assert.IsFalse(command.IsUnset(Param(command, "Count")));
            Assert.AreEqual("give 3 []\n", Printer.PrintCommand(command));
        }

        [Test]
        public void CreateNode_BlocksEmpty()
        {
            Registry.TryGetTemplates(typeof(Branch), out IReadOnlyList<ScriptTemplate> templates);

            Assert.AreEqual(Lines("if []"), Printer.PrintCommand((Command)templates[0].CreateNode()));
        }
    }

    // Исполнение файлов с незаданными параметрами
    public sealed class ScriptUnsetParamExecutionTests : ScriptTestBase
    {
        private static ScriptRegistry m_Registry;

        private static ScriptRegistry Registry
            => m_Registry ??= ScriptRegistry.Build(ScriptLanguageTypes.All());

        private Probe Run(params string[] lines)
        {
            var text = string.Join("\n", lines);
            var result = new ScriptParser(Registry, null, new TestVariableResolver()).Parse("test", ScriptFileKind.Script, text);
            Assert.IsTrue(result.IsLoadable, result.ToString());
            return RunFile(Library.Add(result.File));
        }

        private static void ExpectSkipped(string command, int line, string param)
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex($"'{command}' at test:{line}: .*\\[{param}\\] is not set, the command is skipped"));
        }

        [Test]
        public void Skipped_WithError_NextCommandsRun()
        {
            ExpectSkipped("check", 3, "B");
            ExpectSkipped("call", 4, "Target");

            var probe = Run(
                "Start:",
                "    mark \"a\"",
                "    check [[1 + []] + 2]",
                "    call []",
                "    mark \"b\"");

            Assert.IsTrue(probe.IsCompleted);
            Assert.IsNull(probe.Exception);
            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void If_WithoutCondition_SkippedWithBothBranches()
        {
            ExpectSkipped("if", 2, "Condition");

            Run("Start:", "    if []", "        mark \"yes\"", "    else", "        mark \"no\"", "    mark \"after\"");

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "after" }));
        }

        [Test]
        public void Parallel_SkipsOnlyUnsetCommand()
        {
            ExpectSkipped("goto", 4, "Target");

            Run("Start:", "    parallel", "        mark \"a\"", "        goto []", "        mark \"b\"");

            Assert.That(Trace.Entries, Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void OtherExecutionErrors_AbortAsBefore()
        {
            LogAssert.Expect(LogType.Error, new Regex("'goto' at test:2: Section 'Missing' not found"));

            Run("Start:", "    goto Missing", "    mark \"after\"");

            Assert.IsEmpty(Trace.Entries);
        }
    }
}
