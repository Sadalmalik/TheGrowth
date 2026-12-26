using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Cards;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.SceneObjects;

namespace TheGrowth.Tests.EditMode.Scripting
{
#region Test nodes

    [Script("test_undescribed", "undescribed")]
    public sealed class UndescribedCondition : Condition
    {
        public override bool Check(ScriptContext context)
        {
            return true;
        }
    }

    [Script("test_empty_info", "empty info")]
    [ScriptInfo("", " ")]
    public sealed class EmptyInfoCondition : Condition
    {
        public override bool Check(ScriptContext context)
        {
            return true;
        }
    }

    // Категория команд у условия
    [Script("test_misplaced", "misplaced")]
    [ScriptInfo(ScriptCategory.Cards, "Условие в категории команд.")]
    public sealed class MisplacedCondition : Condition
    {
        public override bool Check(ScriptContext context)
        {
            return true;
        }
    }

    [Script("test_english", "english")]
    [ScriptInfo(ScriptCategory.Game, "Not translated")]
    public sealed class EnglishCommand : InstantCommand
    {
        protected override void Run(ScriptContext context)
        {
        }
    }

    [Script("test_described", "described")]
    [Script("test_described", "described [Value]")]
    [ScriptInfo(ScriptCategory.Game, "Тестовая команда.")]
    public sealed class DescribedCommand : InstantCommand
    {
        public int Value;

        protected override void Run(ScriptContext context)
        {
        }
    }

#endregion

    /// <summary>
    /// Каталог узлов (<see cref="ScriptInfoAttribute"/>): в языке игры категория и описание есть у каждого узла, описание - у
    /// каждого свойства, хука и игрового события. Узел без них - ошибка этого теста, а не реестра: на разбор и исполнение
    /// описание не влияет. Тестовые сборки в реестр игры не входят, их узлы описывать не нужно.
    /// </summary>
    public sealed class ScriptCatalogTests
    {
        // Больше не помещается под списком SearchPopup шириной 280: четыре строки
        private const int MaxDescriptionLength = 160;

        private static List<string> FindProblems(ScriptRegistry registry)
        {
            var problems = new List<string>();
            foreach (var template in registry.Templates)
            {
                bool isCommand = template.NodeKind == ScriptNodeKind.Command;
                var categories = isCommand ? ScriptCategory.Commands : ScriptCategory.Values;
                if (string.IsNullOrWhiteSpace(template.Category))
                    problems.Add($"{template}: no category");
                else if (!categories.Contains(template.Category))
                    problems.Add($"{template}: category '{template.Category}' is not for {template.NodeKind}");

                AddDescriptionProblem(template.ToString(), template.Description, problems);
            }

            foreach (var property in registry.Properties)
                AddDescriptionProblem(property.ToString(), property.Description, problems);

            return problems;
        }

        private static void AddDescriptionProblem(string item, string description, List<string> problems)
        {
            if (string.IsNullOrWhiteSpace(description))
                problems.Add($"{item}: no description");
            else if (!description.Any(IsRussian))
                problems.Add($"{item}: description is not in Russian");
            else if (description.Length > MaxDescriptionLength)
                problems.Add($"{item}: description is {description.Length} characters, the limit is {MaxDescriptionLength}");
        }

        private static bool IsRussian(char c)
        {
            return c is >= 'А' and <= 'я' or 'Ё' or 'ё';
        }

        [Test]
        public void GameLanguage_NodesAndProperties_AreDescribed()
        {
            var registry = ScriptRegistry.FromLoadedAssemblies();

            Assert.IsNotEmpty(registry.Templates);
            Assert.IsNotEmpty(registry.Properties);
            Assert.That(FindProblems(registry), Is.Empty);
        }

        [Test]
        public void GameLanguage_Templates_AreEnglish()
        {
            var texts = ScriptRegistry.FromLoadedAssemblies().Templates.Select(template => template.Text);

            Assert.That(texts.Where(text => text.Any(IsRussian)), Is.Empty);
        }

        [Test]
        public void GameLanguage_EveryCategoryIsUsed()
        {
            var registry = ScriptRegistry.FromLoadedAssemblies();
            var commands = registry.Commands.Select(template => template.Category);
            var values = registry.Templates.Except(registry.Commands).Select(template => template.Category);

            Assert.That(commands.Distinct(), Is.EquivalentTo(ScriptCategory.Commands));
            Assert.That(values.Distinct(), Is.EquivalentTo(ScriptCategory.Values));
        }

        [Test]
        public void HooksAndGameEvents_AreDescribed()
        {
            var problems = new List<string>();
            foreach (var section in CardHooks.All.Concat(SceneObjectHooks.All).Concat(GameEvents.All))
                AddDescriptionProblem(section.Name, section.Description, problems);

            Assert.That(problems, Is.Empty);
        }

        // Имя хука или события - константа; без записи в All у него нет описания и его не предложит редактор
        [Test]
        public void HookAndGameEventConstants_AreInAll()
        {
            var events = GetConstants(typeof(GameEvents)).Where(name => name != GameEvents.ScriptId);

            Assert.That(CardHooks.All.Select(hook => hook.Name), Is.EquivalentTo(GetConstants(typeof(CardHooks))));
            Assert.That(
                SceneObjectHooks.All.Select(hook => hook.Name),
                Is.EquivalentTo(GetConstants(typeof(SceneObjectHooks))));
            Assert.That(GameEvents.All.Select(known => known.Name), Is.EquivalentTo(events));
        }

        private static IEnumerable<string> GetConstants(Type type)
        {
            return type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => (string)field.GetRawConstantValue());
        }

        [TestCase(typeof(UndescribedCondition), "no category", "no description")]
        [TestCase(typeof(EmptyInfoCondition), "no category", "no description")]
        [TestCase(typeof(MisplacedCondition), "category 'Cards' is not for Condition")]
        [TestCase(typeof(EnglishCommand), "description is not in Russian")]
        public void InvalidInfo_IsReported(Type type, params string[] expected)
        {
            var problems = FindProblems(ScriptRegistry.Build(new[] { type }));

            Assert.AreEqual(expected.Length, problems.Count, string.Join("\n", problems));
            for (var i = 0; i < expected.Length; i++)
                StringAssert.Contains(expected[i], problems[i]);
        }

        [Test]
        public void PropertyWithoutDescription_IsReported()
        {
            var registry = ScriptRegistry.Build(new[] { typeof(TestBagLanguage) });

            var problems = FindProblems(registry);

            Assert.AreEqual(1, problems.Count, string.Join("\n", problems));
            StringAssert.Contains("Bag -> [TestBag]: no description", problems[0]);
        }

        [Test]
        public void Info_IsSharedByTemplatesOfClass()
        {
            var registry = ScriptRegistry.Build(new[] { typeof(DescribedCommand) });

            Assert.AreEqual(2, registry.Commands.Count);
            foreach (var template in registry.Commands)
            {
                Assert.AreEqual(ScriptCategory.Game, template.Category);
                Assert.AreEqual("Тестовая команда.", template.Description);
            }
        }
    }
}
