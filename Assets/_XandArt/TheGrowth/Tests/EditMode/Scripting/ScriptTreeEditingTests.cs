using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Controls;
using TheGrowth.EditorTools.Scripting;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Правки дерева (ScriptTreeEditing) и пункты списков (ScriptValueItems) без окна: текст до и после
    public sealed class ScriptTreeEditingTests
    {
        private const ScriptFileKind Kind = ScriptFileKind.Script;

        private ScriptTreeEditing m_Editing;
        private ScriptValueItems m_Items;

        [SetUp]
        public void SetUp()
        {
            m_Editing = new ScriptTreeEditing(ScriptViewTestKit.Language);
            m_Items = new ScriptValueItems(ScriptViewTestKit.Language);
        }

        private static IEnumerable<ScriptSegment> GetSegments(ScriptDocument document)
        {
            return document.GetBlocks().SelectMany(block => block.Rows).SelectMany(row => row.Segments);
        }

        // Место сегмента по его тексту на экране; index - который из одинаковых
        private static ScriptPlace Find(ScriptDocument document, string segment, int index = 0)
        {
            var found = GetSegments(document)
                .Where(item => item.Place != null && item.ToString() == segment)
                .ToList();
            Assert.Greater(found.Count, index, $"'{segment}' in:\n{ScriptViewTestKit.Dump(document)}");
            return found[index].Place;
        }

        private static string Print(ScriptFile file)
        {
            var printed = new ScriptEditing(ScriptViewTestKit.Language).Print(file, Kind);
            Assert.IsTrue(printed.IsValid, string.Join("\n", printed.Errors));
            return printed.Text;
        }

        private List<SearchPopupItem> GetItems(ScriptDocument document, ScriptPlace place)
        {
            return m_Items.Create(place, document.File, Kind);
        }

        // Выбрать пункт списка, как в редакторе; результат - новый документ
        private ScriptDocument Pick(ScriptDocument document, string segment, string item, int index = 0)
        {
            var place = Find(document, segment, index);
            var items = GetItems(document, place);
            var found = items.FirstOrDefault(candidate => candidate.Name == item);
            Assert.IsNotNull(found, $"'{item}' in: {string.Join(", ", items.Select(candidate => candidate.Name))}");
            var choice = (ScriptValueChoice)found.Value;
            var file = choice.Template != null
                ? m_Editing.SetNode(document.File, place, choice.Template)
                : m_Editing.Replace(document.File, place, choice.Value);
            return ScriptViewTestKit.Create(Print(file));
        }

        private ScriptDocument Type(ScriptDocument document, string segment, string text, int index = 0)
        {
            var place = Find(document, segment, index);
            var type = GetItems(document, place)
                .Select(item => ((ScriptValueChoice)item.Value).Literal)
                .First(literal => literal != null);
            Assert.IsTrue(m_Items.TryParseLiteral(place, type, Kind, text, out object value, out string error), error);
            return ScriptViewTestKit.Create(Print(m_Editing.Replace(document.File, place, value)));
        }

        private static void AreEqual(string expected, ScriptDocument document)
        {
            Assert.AreEqual(expected, document.Text);
        }

#region Assembly from nothing

        [Test]
        public void AllowedMoves_AssembledByPicking()
        {
            var document = ScriptViewTestKit.Create("AllowedMoves -> []\n");
            document = Pick(document, "any slot", "except");
            document = Pick(document, "slots", "slots in shape around card");
            document = Pick(document, "shape", "square size unit rotated angle scaled scale x scale z");
            AreEqual("AllowedMoves -> [[slots in [square []m rotated 0 scaled 1 1] around []] except []]\n", document);

            document = Type(document, "size", "2,5");
            document = Type(document, "0", "45");
            document = Pick(document, "card", "hero");
            document = Pick(document, "slots", "slot of card");
            document = Pick(document, "card", "hero");
            AreEqual(
                "AllowedMoves -> [[slots in [square 2.5m rotated 45 scaled 1 1] around [hero]] except [slot of [hero]]]\n",
                document);
            Assert.IsEmpty(document.Errors);
        }

        [Test]
        public void Condition_AssembledByPicking()
        {
            var document = ScriptViewTestKit.Create("S:\n    if []\n        end turn\n");
            document = Pick(document, "condition", "or");
            document = Pick(document, "condition", "target has tag tag", index: 1);
            document = Pick(document, "target", "active card");
            document = Pick(document, "tag", "Monster");
            document = Pick(document, "condition", "number operator number", index: 1);
            document = Pick(document, "number", "charges");
            document = Pick(document, "card", "hero");
            document = Pick(document, "operator", "<=");
            document = Type(document, "number", "3");
            AreEqual("S:\n    if [[[active card] has tag Monster] or [[hero].charges <= 3]]\n        end turn\n", document);
            Assert.IsEmpty(document.Errors);
        }

#endregion


#region Replacing

        [Test]
        public void Replace_SourceTreeIsKept()
        {
            const string text = "S:\n    if [[chance 50%] or [chance 10%]]\n        reveal [hero]\n";
            var document = ScriptViewTestKit.Create(text);

            var changed = Type(document, "10%", "20");

            AreEqual(text.Replace("10%", "20%"), changed);
            Assert.AreEqual(text, Print(document.File), "the tree on the screen is not changed");
        }

        [Test]
        public void Replace_UnsetProperty_SharedValueIsKept()
        {
            ScriptViewTestKit.Language.Parser.Registry.TryGetProperty("AllowedMoves", out ScriptPropertyDeclaration declaration);
            var unset = declaration.Unset;
            var document = ScriptViewTestKit.Create("/// Title\nAllowedMoves -> []\n");

            var changed = Pick(document, "any slot", "free slots");

            AreEqual("/// Title\nAllowedMoves -> [free slots]\n", changed);
            Assert.AreSame(unset, declaration.Unset);
            var place = changed.Sections[0].Group.Place;
            AreEqual(
                "/// Title\nAllowedMoves -> []\n",
                ScriptViewTestKit.Create(Print(m_Editing.Delete(changed.File, place))));
        }

        [Test]
        public void SetNode_SameNames_KeepParameters()
        {
            var document = ScriptViewTestKit.Create("AllowedMoves -> [slots in [square 2.5m] around [hero]]\n");

            document = Pick(document, "square", "square size unit scaled scale x scale z");
            AreEqual("AllowedMoves -> [slots in [square 2.5m scaled 1 1] around [hero]]\n", document);

            // Число с той же единицей - радиус; масштаба у круга нет
            document = Pick(document, "square", "circle radius unit");
            AreEqual("AllowedMoves -> [slots in [circle 2.5m] around [hero]]\n", document);
        }

        // Размер и единица переходят, угол и масштаб размером не становятся
        [TestCase("line 45 3m", "line", "circle radius unit", "circle 3m")]
        [TestCase("line 45 3 cells", "line", "circle radius unit", "circle 3 cells")]
        [TestCase("line 45 []m", "line", "circle radius unit", "circle []m")]
        [TestCase("square []m rotated 45 scaled 2 3", "square", "circle radius unit", "circle []m")]
        [TestCase("square 2 cells rotated 45", "square", "rhombus size unit", "rhombus 2 cells")]
        [TestCase("circle 2 cells", "circle", "rhombus size unit", "rhombus 2 cells")]
        [TestCase("rhombus 2 cells", "rhombus", "ray angle length unit", "ray 0 2 cells")]
        [TestCase("ray 90 1.5m", "ray", "line angle length unit", "line 90 1.5m")]
        public void SetNode_Shape_SizeAndUnit(string shape, string word, string item, string expected)
        {
            var document = ScriptViewTestKit.Create($"AllowedMoves -> [slots in [{shape}] around [hero]]\n");

            document = Pick(document, word, item);

            AreEqual($"AllowedMoves -> [slots in [{expected}] around [hero]]\n", document);
        }

        [Test]
        public void ShapeUnit_ChosenFromList()
        {
            var document = ScriptViewTestKit.Create("AllowedMoves -> [slots in [square 2m] around [hero]]\n");
            var items = GetItems(document, Find(document, "m"));
            Assert.That(items.Select(item => item.Name), Is.EqualTo(new[] { "m", "cells" }));
            Assert.IsTrue(items[0].IsCurrent);

            document = Pick(document, "m", "cells");
            AreEqual("AllowedMoves -> [slots in [square 2 cells] around [hero]]\n", document);
            document = Pick(document, "cells", "m");
            AreEqual("AllowedMoves -> [slots in [square 2m] around [hero]]\n", document);
        }

        [Test]
        public void SetNode_Command_KeepsTitleAndLineId()
        {
            var document = ScriptViewTestKit.Create("S:\n    /// Title\n    flip [hero] #abc123\n");
            var place = ScriptPlace.InSection(document.File.Sections[0], 0);
            var reveal = ScriptViewTestKit.Create("S:\n    reveal [hero]\n").File.Sections[0].Commands[0];
            var template = ScriptViewTestKit.Language.Parser.Registry.ChooseTemplate(reveal);

            var changed = m_Editing.SetNode(document.File, place, template);

            Assert.AreEqual("S:\n    /// Title\n    reveal [hero] #abc123\n", Print(changed));
            var command = changed.Sections[0].Commands[0];
            Assert.AreEqual(3, command.Location.Line);
        }

        [Test]
        public void PrintAndParse_PlaceOfCommand_Throws()
        {
            var document = ScriptViewTestKit.Create("S:\n    end turn\n");
            var place = ScriptPlace.InSection(document.File.Sections[0], 0);

            Assert.Throws<ArgumentException>(() => m_Editing.Print(place));
            Assert.Throws<ArgumentException>(() => m_Editing.TryParse(place, Kind, "end turn", out _, out _));
        }

        [Test]
        public void SetNode_ByType_KeepsExpression()
        {
            var document = ScriptViewTestKit.Create("S:\n    reveal [card under [active card]]\n");

            document = Pick(document, "card under", "top card of slot");

            AreEqual("S:\n    reveal [top card of []]\n", document);
            document = Pick(document, "slot", "slot of card");
            document = Pick(document, "card", "active card");
            document = Pick(document, "top card of", "card under card");
            AreEqual("S:\n    reveal [card under []]\n", document);
        }

        [Test]
        public void SetNode_Chain_ConvertedWhole()
        {
            var document = ScriptViewTestKit.Create(
                "S:\n    if [[[chance 1%] or [chance 2%]] or [chance 3%]]\n        end turn\n");

            document = Pick(document, "or", "and");

            AreEqual("S:\n    if [[[chance 1%] and [chance 2%]] and [chance 3%]]\n        end turn\n", document);
        }

        [Test]
        public void Variable_Owner_Replaced_AndKept()
        {
            var document = ScriptViewTestKit.Create("S:\n    set [hero].charges to 1\n");

            document = Pick(document, "hero", "active card");
            AreEqual("S:\n    set [active card].charges to 1\n", document);

            document = ScriptViewTestKit.Create(Print(m_Editing.Delete(document.File, Find(document, "active card"))));
            AreEqual("S:\n    set [].charges to 1\n", document);
        }

        [Test]
        public void Variable_OtherType_UnfitValueIsUnset()
        {
            var document = ScriptViewTestKit.Create("S:\n    set $coins to 5\n");

            AreEqual("S:\n    set $trust_lucia to 5\n", Pick(document, "$coins", "trust_lucia"));
            AreEqual("S:\n    set $met_lucia to []\n", Pick(document, "$coins", "met_lucia"));
            var cleared = m_Editing.Delete(document.File, Find(document, "$coins"));
            Assert.AreEqual("S:\n    set [] to 5\n", Print(cleared));
        }

        [Test]
        public void Commands_ReplacedAsList()
        {
            var document = ScriptViewTestKit.Create("S:\n    end turn\n    if [chance 50%]\n        reveal [hero]\n");
            var section = document.File.Sections[0];
            var all = ScriptPlace.InSection(section);

            var reversed = m_Editing.Replace(document.File, all, section.Commands.Reverse().ToList());
            Assert.AreEqual("S:\n    if [chance 50%]\n        reveal [hero]\n    end turn\n", Print(reversed));

            var removed = m_Editing.Replace(document.File, ScriptPlace.InSection(section, 1), null);
            Assert.AreEqual("S:\n    end turn\n", Print(removed));

            var block = document.Sections[0].Group.Blocks[1].Rows[0].Groups[0];
            var added = m_Editing.Replace(document.File, block.Place, new[] { section.Commands[0], section.Commands[0] });
            Assert.AreEqual("S:\n    end turn\n    if [chance 50%]\n        end turn\n        end turn\n", Print(added));
        }

#endregion


#region Operators

        [Test]
        public void AddOperand_RemoveOperand_OperatorDisappears()
        {
            var document = ScriptViewTestKit.Create("S:\n    if [[chance 1%] or [chance 2%]]\n        end turn\n");
            var added = ScriptViewTestKit.Create(Print(m_Editing.AddOperand(document.File, Find(document, "or"))));
            AreEqual("S:\n    if [[[chance 1%] or [chance 2%]] or []]\n        end turn\n", added);

            // Операнд из середины цепочки
            var place = Find(added, "chance", 1);
            var removed = ScriptViewTestKit.Create(Print(m_Editing.Delete(added.File, place)));
            AreEqual("S:\n    if [[chance 1%] or []]\n        end turn\n", removed);

            var single = m_Editing.Delete(removed.File, Find(removed, "condition", 1));
            Assert.AreEqual("S:\n    if [chance 1%]\n        end turn\n", Print(single));

            var unset = m_Editing.Delete(removed.File, Find(removed, "chance"));
            Assert.AreEqual("S:\n    if []\n        end turn\n", Print(unset));
        }

        [Test]
        public void Wrap_ByTypeOfPlace()
        {
            var document = ScriptViewTestKit.Create("AllowedMoves -> [slot of [hero]]\nS:\n    if []\n        end turn\n");
            var place = Find(document, "slot of");

            var wrappers = m_Editing.GetWrappers(place, Kind);

            Assert.That(wrappers.Select(ScriptTemplateLabel.GetText), Is.EqualTo(new[] { "or", "and", "except" }));
            var wrapped = m_Editing.Wrap(document.File, place, wrappers[2]);
            StringAssert.StartsWith("AllowedMoves -> [[slot of [hero]] except []]\n", Print(wrapped));
            Assert.IsEmpty(m_Editing.GetWrappers(Find(document, "hero"), Kind), "one card, not a set");
            Assert.IsEmpty(m_Editing.GetWrappers(Find(document, "condition"), Kind), "nothing to wrap");
        }

        [Test]
        public void Clipboard_ValueOfEveryKind_ReadsBack()
        {
            var document = ScriptViewTestKit.Create(
                "S:\n    set [hero].charges to 5\n    log \"a \\\"b\\\"\"\n    call Next\n" +
                "    if [[hero] has tag Monster]\n        end expedition with victory\n\nNext:\n    end turn\n");
            var places = GetSegments(document)
                .Select(segment => segment.Place)
                .Where(place => place != null)
                .ToList();
            Assert.Greater(places.Count, 7);

            foreach (var place in places)
            {
                var text = m_Editing.Print(place);
                Assert.IsTrue(m_Editing.TryParse(place, Kind, text, out object value, out string error), $"{text}: {error}");
                Assert.AreEqual(document.Text, Print(m_Editing.Replace(document.File, place, value)), text);
            }

            var number = Find(document, "5");
            Assert.IsFalse(m_Editing.TryParse(number, Kind, "[free slots]", out _, out string reason));
            Assert.IsNotEmpty(reason);
            Assert.IsFalse(m_Editing.TryParse(number, Kind, string.Empty, out _, out _));
            Assert.IsFalse(m_Editing.TryParse(number, Kind, "end turn\nend turn", out _, out _));
        }

#endregion


#region Items

        [Test]
        public void Items_GroupsInCategoryOrder_CurrentMarked()
        {
            var document = ScriptViewTestKit.Create("S:\n    reveal [hero]\n");

            var items = GetItems(document, Find(document, "hero"));

            Assert.AreEqual("hero", items.Single(item => item.IsCurrent).Name);
            Assert.AreEqual(ScriptCategory.Context, items[0].Group);
            var groups = items.Select(item => item.Group).Distinct().ToList();
            var known = ScriptCategory.Values.Where(groups.Contains).ToList();
            Assert.That(groups.Where(known.Contains), Is.EqualTo(known));
            Assert.IsTrue(items.All(item => !string.IsNullOrEmpty(item.Description)), "every node is described");
            Assert.IsFalse(items.Any(item => item.Name == "free slots"));
        }

        [Test]
        public void Items_Number_VariablesOfItsType()
        {
            var document = ScriptViewTestKit.Create("S:\n    add 1 to turns left\n");

            var items = GetItems(document, Find(document, "1"));

            var variables = items.Where(item => item.Group == ScriptCategory.Variables).Select(item => item.Name).ToList();
            CollectionAssert.IsSubsetOf(new[] { "coins", "trust_lucia", "charges" }, variables);
            CollectionAssert.DoesNotContain(variables, "met_lucia");
            CollectionAssert.DoesNotContain(variables, "player_name");
            Assert.AreEqual("number", items.Single(item => item.IsCurrent).Name);
        }

        [Test]
        public void Items_Literals()
        {
            var document = ScriptViewTestKit.Create(
                "S:\n    call S\n    create [] in [hand]\n    set $met_lucia to true\n    end expedition with victory\n/// Two\nNext:\n    end turn\n");

            var sections = GetItems(document, Find(document, "S"));
            Assert.That(sections.Take(2).Select(item => item.Name), Is.EqualTo(new[] { "S", "Next" }));
            Assert.IsTrue(sections[0].IsCurrent);
            Assert.AreEqual("Two", sections[1].Description);
            Assert.IsTrue(sections.Any(item => item.Name == "Cards.HeroStep" && item.Group == "Cards"));

            var models = GetItems(document, Find(document, "model")).Select(item => item.Name).ToList();
            CollectionAssert.Contains(models, "Monster");
            var values = GetItems(document, Find(document, "true"));
            Assert.That(values.Take(2).Select(item => item.Name), Is.EqualTo(new[] { "true", "false" }));
            Assert.IsTrue(values[0].IsCurrent);
            var results = GetItems(document, Find(document, "victory"));
            Assert.That(results.Select(item => item.Name), Is.EquivalentTo(new[] { "victory", "defeat" }));
        }

        [Test]
        public void InlineLiteral_OnlyForLiteralOrSingleChoice()
        {
            var document = ScriptViewTestKit.Create(
                "S:\n    add 1 to turns left\n    add [] to turns left\n    log []\n    add $coins to turns left\n");

            Assert.AreEqual(ScriptValueKind.Integer, GetInlineLiteral(document, "1").Kind);
            Assert.AreEqual(ScriptValueKind.String, GetInlineLiteral(document, "message").Kind, "nothing else to choose");
            Assert.IsNull(GetInlineLiteral(document, "amount"));
            Assert.IsNull(GetInlineLiteral(document, "$coins"));
        }

        private ScriptValueType GetInlineLiteral(ScriptDocument document, string segment)
        {
            var place = Find(document, segment);
            return ScriptValueItems.GetInlineLiteral(place, GetItems(document, place));
        }

        [TestCase("1.5")]
        [TestCase("abc")]
        [TestCase("")]
        [TestCase("$coins")]
        public void TryParseLiteral_Wrong_Reason(string text)
        {
            var document = ScriptViewTestKit.Create("S:\n    add 1 to turns left\n");
            var place = Find(document, "1");
            var type = ScriptValueItems.GetInlineLiteral(place, GetItems(document, place));

            Assert.IsFalse(m_Items.TryParseLiteral(place, type, Kind, text, out _, out string error));

            Assert.IsNotEmpty(error);
        }

#endregion


#region Nothing is lost

        [Test]
        public void BrokenLines_Comments_Titles_Survive()
        {
            const string text =
                "/// Moves\nAllowedMoves -> [bad thing]\n\n/// Section\nS:\n    // before\n    unknown  command [x\n    /// Block\n    if [chance 50%]\n" +
                "        // inside\n        reveal   [heroo]\n    else\n        end turn\n    // after\n";
            var document = ScriptViewTestKit.Create(text);

            document = Type(document, "50%", "60");

            AreEqual(text.Replace("50%", "60%"), document);
            Assert.AreEqual(3, document.Errors.Count);
        }

        // Каждое значение каждого файла контента: другое значение и обратно
        [TestCaseSource(typeof(ScriptViewTestKit), nameof(ScriptViewTestKit.GetContentPaths))]
        public void Content_EditAndBack_SameText(string path)
        {
            var id = ScriptParser.GetFileId(path);
            var document = ScriptViewTestKit.Create(File.ReadAllText(path), id);
            Assert.IsNull(document.Blocker);
            var normalized = Print(document.File);
            document = ScriptViewTestKit.Create(normalized, id);
            var count = GetPlaces(document).Count;
            for (var i = 0; i < count; i++)
            {
                var place = GetPlaces(document)[i];
                var original = place.IsUnset ? null : place.GetNode();
                var cleared = m_Editing.Replace(document.File, place, null);
                var text = Print(cleared);
                Assert.AreEqual(normalized, Print(document.File), $"{place.Param?.Name}: the source tree is changed");
                if (original == null)
                    continue;

                Assert.AreNotEqual(normalized, text);
                var again = ScriptViewTestKit.Create(text, id);
                var target = FindSame(again, document, place);
                var restored = m_Editing.Replace(again.File, target, original);
                Assert.AreEqual(normalized, Print(restored), $"{place.Param?.Name} in:\n{text}");
            }
        }

        private static List<ScriptPlace> GetPlaces(ScriptDocument document)
        {
            return GetSegments(document)
                .Select(segment => segment.Place)
                .Where(place => place is { IsVariableOwner: false } && place.Param?.TypeSource == null && !IsTypeSource(place))
                .Distinct()
                .ToList();
        }

        // Без переменной тип значения неизвестен: "set [] to 1" и назад - значение то же, но это проверяют отдельные тесты
        private static bool IsTypeSource(ScriptPlace place)
        {
            return place.Type.Kind == ScriptValueKind.Variable;
        }

        // То же место в другом дереве: шаги от секции или свойства
        private static ScriptPlace FindSame(ScriptDocument target, ScriptDocument source, ScriptPlace place)
        {
            if (place.Container == null)
            {
                if (place.Parent is ScriptProperty property)
                {
                    var index = source.File.Properties.ToList().IndexOf(property);
                    return ScriptPlace.InProperty(target.File.Properties[index], place.Type);
                }

                var section = source.File.Sections.ToList().IndexOf((ScriptSection)place.Parent);
                return ScriptPlace.InSection(target.File.Sections[section], place.Index);
            }

            var result = FindSame(target, source, place.Container).GetChild(place.Param, place.Index);
            return place.IsVariableOwner ? result.GetVariableOwner(place.Type) : result;
        }

#endregion
    }
}
