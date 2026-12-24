using System;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Scripting;

namespace TheGrowth.Tests.EditMode.Scripting
{
    /// <summary>
    /// Правка скрипта в инспекторе (<see cref="ScriptEditing"/>): каноническая печать, ошибки с номерами строк, запрет записи;
    /// текст не зависит от имени класса команды.
    /// </summary>
    public sealed class ScriptEditingTests
    {
        private static ScriptRegistry Registry(Type probe)
        {
            return ScriptRegistry.Build(ScriptLanguageTypes.All().Concat(new[] { probe }));
        }

        private static ScriptEditing Editing(Type probe, string writeBlocker = null)
        {
            var registry = Registry(probe);
            return new ScriptEditing(new ScriptProjectLanguage(new ScriptParser(registry), blocker: writeBlocker));
        }

        [Test]
        public void Process_ValidText_CanonicalPrint()
        {
            var result = Editing(typeof(RenameProbeA)).Process(
                "test",
                ScriptFileKind.Script,
                "Start:\n    probe   2\n");

            Assert.IsTrue(result.IsValid);
            Assert.AreEqual("Start:\n    probe 2\n", result.Text);
        }

        [Test]
        public void Process_BrokenLine_KeptInText_WithError()
        {
            var result = Editing(typeof(RenameProbeA)).Process(
                "test",
                ScriptFileKind.Script,
                "Start:\n    probe 2\n    unknown command\n");

            Assert.IsTrue(result.IsValid, "the file can be written");
            Assert.AreEqual("Start:\n    probe 2\n    unknown command\n", result.Text);
            Assert.That(result.Errors.Select(error => error.Line), Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void Process_StructureErrors_NoText()
        {
            var result = Editing(typeof(RenameProbeA)).Process(
                "test",
                ScriptFileKind.Script,
                "Start:\n    probe 2\n    /// Lost\n");

            Assert.IsFalse(result.IsValid);
            Assert.IsNull(result.Text, "the title would be lost");
            Assert.That(result.Errors.Select(error => error.Line), Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void Process_OnlyUnsetParams_TextAndErrors()
        {
            var result = Editing(typeof(RenameProbeA)).Process("test", ScriptFileKind.Script, "Start:\n    probe   []\n");

            Assert.IsTrue(result.IsValid, "the file can be written");
            Assert.AreEqual("Start:\n    probe []\n", result.Text);
            Assert.AreEqual(1, result.Errors.Count);
        }

        [Test]
        public void WriteBlocker_Kept()
        {
            Assert.IsNull(Editing(typeof(RenameProbeA)).WriteBlocker);
            Assert.AreEqual("no registry", Editing(typeof(RenameProbeA), "no registry").WriteBlocker);
        }

        [Test]
        public void ClassRename_SameText()
        {
            const string text = "Start:\n    probe 7\n";
            var a = Registry(typeof(RenameProbeA));
            var b = Registry(typeof(RenameProbeB));

            var fileA = new ScriptParser(a).Parse("test", ScriptFileKind.Script, text).File;
            var fileB = new ScriptParser(b).Parse("test", ScriptFileKind.Script, text).File;

            Assert.IsInstanceOf<RenameProbeA>(fileA.Sections[0].Commands[0]);
            Assert.IsInstanceOf<RenameProbeB>(
                fileB.Sections[0].Commands[0],
                "the same text parses into the renamed class");
            Assert.AreEqual(text, new ScriptPrinter(a).Print(fileA));
            Assert.AreEqual(
                text,
                new ScriptPrinter(b).Print(fileB),
                "the text depends on the template, not on the class name");
        }
    }

    // Команда до "переименования" класса
    [Script("probe", "probe [Value]")]
    public sealed class RenameProbeA : InstantCommand
    {
        public int Value;

        protected override void Run(ScriptContext context)
        {
        }
    }

    // Та же команда после "переименования" класса: шаблон и имя в атрибуте те же
    [Script("probe", "probe [Value]")]
    public sealed class RenameProbeB : InstantCommand
    {
        public int Value;

        protected override void Run(ScriptContext context)
        {
        }
    }
}
