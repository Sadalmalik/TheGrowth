using System;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Scripting;

namespace TheGrowth.Tests.EditMode.Scripting
{
    /// <summary>
    /// Правка скрипта в инспекторе (<see cref="ScriptEditing"/>): каноническая печать, ошибки с номерами строк;
    /// текст не зависит от имени класса команды.
    /// </summary>
    public sealed class ScriptEditingTests
    {
        private static ScriptRegistry Registry(Type probe)
        {
            return ScriptRegistry.Build(ScriptLanguageTypes.All().Concat(new[] { probe }));
        }

        // Разобрать и напечатать, как после правки
        private static ScriptCanonicalText Print(string text)
        {
            var parser = new ScriptParser(Registry(typeof(RenameProbeA)));
            var file = parser.Parse("test", ScriptFileKind.Script, text).File;
            return new ScriptEditing(new ScriptProjectLanguage(parser)).Print(file, ScriptFileKind.Script);
        }

        [Test]
        public void Print_ValidText_CanonicalPrint()
        {
            var result = Print("Start:\n    probe   2\n");

            Assert.IsTrue(result.IsValid);
            Assert.AreEqual("Start:\n    probe 2\n", result.Text);
        }

        [Test]
        public void Print_BrokenLine_KeptInText_WithError()
        {
            var result = Print("Start:\n    probe 2\n    unknown command\n");

            Assert.IsTrue(result.IsValid, "the file can be written");
            Assert.AreEqual("Start:\n    probe 2\n    unknown command\n", result.Text);
            Assert.That(result.Errors.Select(error => error.Line), Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void Print_OnlyUnsetParams_TextAndErrors()
        {
            var result = Print("Start:\n    probe   []\n");

            Assert.IsTrue(result.IsValid, "the file can be written");
            Assert.AreEqual("Start:\n    probe []\n", result.Text);
            Assert.AreEqual(1, result.Errors.Count);
        }

        // Неразобранная строка, которая читается обратно командой: дерево другое, писать нельзя
        [Test]
        public void Print_BrokenLineDisappears_NoText()
        {
            var parser = new ScriptParser(Registry(typeof(RenameProbeA)));
            var broken = new BrokenCommand("probe 2", Array.Empty<ScriptError>());
            var file = new ScriptFile("test", new[] { new ScriptSection("S", new Command[] { broken }) });

            var result = new ScriptEditing(new ScriptProjectLanguage(parser)).Print(file, ScriptFileKind.Script);

            Assert.IsFalse(result.IsValid);
            Assert.IsNotEmpty(result.Errors);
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
