using System.Text.RegularExpressions;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Scripting
{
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
