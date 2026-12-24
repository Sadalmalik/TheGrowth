using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Scripting.Text;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Model.Cards;

namespace TheGrowth.Tests.EditMode.Scripting
{
    // Дерево скрипта в блоках строк (ScriptDocument): вид строк, места узлов, ошибки
    public sealed class ScriptDocumentTests
    {
        private static string Lines(params string[] lines)
        {
            return string.Join("\n", lines) + "\n";
        }

        private static void AssertDump(string text, params string[] expected)
        {
            Assert.AreEqual(Lines(expected), ScriptViewTestKit.Dump(ScriptViewTestKit.Create(text)));
        }

        // Одна команда в секции S
        private static ScriptBlock CreateCommand(string line)
        {
            var document = ScriptViewTestKit.Create($"S:\n    {line}\n");
            Assert.IsNull(document.Blocker);
            return document.Sections[0].Group.Blocks.Single();
        }

#region Content

        // Узлы дерева, комментарии, заголовки и слова файла есть в строках
        [TestCaseSource(typeof(ScriptViewTestKit), nameof(ScriptViewTestKit.GetContentPaths))]
        public void Content_NothingLost(string path)
        {
            var text = File.ReadAllText(path);

            var document = ScriptViewTestKit.Create(text, ScriptParser.GetFileId(path));

            Assert.IsNull(document.Blocker);
            Assert.IsEmpty(document.Errors);
            AssertNodesShown(document);

            var shown = ScriptViewTestKit.Dump(document);
            foreach (var line in text.Split('\n').Select(line => line.Trim()))
            {
                if (!line.StartsWith(ScriptSyntax.CommentPrefix))
                    continue;

                var expected = ScriptSyntax.IsTitle(line) ? line.Substring(ScriptSyntax.TitlePrefix.Length).Trim() : line;
                StringAssert.Contains(expected, shown);
            }

            AssertWordsShown(text, document);
        }

        private static void AssertNodesShown(ScriptDocument document)
        {
            var shown = new HashSet<object>();
            foreach (var block in document.GetBlocks())
            {
                if (block.Command != null)
                    shown.Add(block.Command);

                foreach (var place in GetPlaces(block))
                    AddWithContainers(place, shown);
            }

            var nodes = new List<object>();
            foreach (var property in document.File.Properties)
                CollectNodes(property.Value, nodes);

            foreach (var command in document.File.Sections.SelectMany(section => section.Commands))
                CollectNodes(command, nodes);

            Assert.IsNotEmpty(nodes);
            foreach (var node in nodes)
                Assert.That(shown.Contains(node), $"{node} is not shown");
        }

        private static IEnumerable<ScriptPlace> GetPlaces(ScriptBlock block)
        {
            yield return block.Place;
            foreach (var row in block.Rows)
            {
                foreach (var segment in row.Segments.Where(item => item.Place != null))
                    yield return segment.Place;

                foreach (var group in row.Groups)
                    yield return group.Place;
            }
        }

        // От любого места поднимаемся до секции или свойства
        private static void AddWithContainers(ScriptPlace place, HashSet<object> shown)
        {
            for (; place.Container != null; place = place.Container)
            {
                shown.Add(place.GetNode());
                Assert.AreSame(place.Parent, place.Container.GetNode());
            }

            shown.Add(place.GetNode());
            Assert.That(place.Parent is ScriptSection or ScriptProperty, $"{place.Parent}");
        }

        private static void CollectNodes(object value, List<object> nodes)
        {
            var node = ScriptPlace.Unwrap(value);
            if (node is not ScriptNode)
                return;

            nodes.Add(node);
            var template = ScriptViewTestKit.Language.Parser.Registry.ChooseTemplate(node);
            foreach (var param in template?.Params ?? new ScriptParam[0])
            {
                var child = param.Field.GetValue(node);
                if (child is IList list)
                {
                    foreach (var item in list)
                        CollectNodes(item, nodes);
                }
                else
                {
                    CollectNodes(child, nodes);
                }
            }
        }

        // Каждое слово кода показано не реже, чем стоит в файле; or и and цепочки - один раз на список
        private static void AssertWordsShown(string text, ScriptDocument document)
        {
            var code = text.Split('\n').Where(line => !line.TrimStart().StartsWith(ScriptSyntax.CommentPrefix));
            var rows = document.GetBlocks()
                .Where(block => block.Command is not Comment)
                .SelectMany(block => block.Rows)
                .Select(row => row.Text);
            var keys = document.Sections.Select(section => section.Key);
            var shown = GetWords(rows.Concat(keys));
            foreach (var group in GetWords(code).GroupBy(word => word))
            {
                var expected = group.Key is "or" or "and" ? 1 : group.Count();
                Assert.GreaterOrEqual(shown.Count(word => word == group.Key), expected, $"'{group.Key}'");
            }
        }

        private static List<string> GetWords(IEnumerable<string> lines)
        {
            return lines
                .SelectMany(line => Tokenizer.Tokenize(line.Replace("≤", "<=").Replace("≥", ">=")))
                .Select(token => token.Text)
                .Where(word => word != "[" && word != "]" && word != ":")
                .ToList();
        }

#endregion


#region Rows

        [Test]
        public void Expression_AsTree()
        {
            AssertDump(
                Lines(
                    "/// Cross",
                    "AllowedMoves -> [[slots in [[line 0 2.25m] or [line 90 3m]] around [active card]] except [[slot of [active card]] or [[slots of [[cards tagged Monster] or [cards tagged Obstacle]]] or [free slots]]]]"),
                "AllowedMoves -> — Cross",
                "  slots in shape around active card",
                "    or",
                "      line 0 2.25 m",
                "      line 90 3 m",
                "  except",
                "    or",
                "      slot of active card",
                "      slots of cards",
                "        or",
                "          cards tagged Monster",
                "          cards tagged Obstacle",
                "      free slots");
        }

        [Test]
        public void Commands_WithBlocksTitlesAndComments()
        {
            AssertDump(
                Lines(
                    "Spend:",
                    "    // note",
                    "    add -1 to [active card].charges",
                    "    /// Charges are left",
                    "    if [[turns left] <= 0]",
                    "        move [active card] to [hand]",
                    "    else",
                    "        call Cards.HeroStep",
                    "    background",
                    "        wait 0.5s"),
                "Spend",
                "  // note",
                "  add -1 to active card.charges",
                "  ▾ Charges are left",
                "    if turns left ≤ 0",
                "      move active card to hand",
                "    else",
                "      call Cards.HeroStep",
                "  background",
                "    wait 0.5s");
        }

        [Test]
        public void ExpressionInCommand_UnderItsRow_BeforeBlock()
        {
            AssertDump(
                Lines(
                    "S:",
                    "    for each card in [cards in [slots in [square 1.5m] around [hero]]]",
                    "        reveal [iterating card]",
                    "    if [[[hero] exists] and [chance 50%]]",
                    "        end turn"),
                "S",
                "  for each card in cards",
                "    cards in slots",
                "      slots in shape around hero",
                "        square 1.5 m",
                "    reveal iterating card",
                "  if condition",
                "    and",
                "      hero exists",
                "      chance 50%",
                "    end turn");
        }

        [TestCase("[[[[hero] exists] or [chance 1%]] or [chance 2%]]")]
        [TestCase("[[[hero] exists] or [[chance 1%] or [chance 2%]]]")]
        public void Chain_OneList_OperandsKeepTheirPlaces(string condition)
        {
            var block = CreateCommand($"if {condition}");

            var list = block.Rows[0].Groups[0].Blocks.Single();
            Assert.AreEqual("or", list.Text);
            var operands = list.Rows[0].Groups.Single().Blocks;
            Assert.That(operands.Select(item => item.Text), Is.EqualTo(new[] { "hero exists", "chance 1%", "chance 2%" }));
            foreach (var operand in operands)
            {
                var parent = (Or)operand.Place.Parent;
                Assert.AreSame(operand.Place.Param.Name == "A" ? parent.A : parent.B, operand.Place.GetNode());
                Assert.AreSame(parent, operand.Place.Container.GetNode());
            }

            Assert.AreEqual(3, operands.Select(item => item.Place).Distinct().Count());
        }

        [Test]
        public void MixedOperators_StayNested()
        {
            AssertDump(
                "S:\n    if [[[chance 1%] and [chance 2%]] or [chance 3%]]\n",
                "S",
                "  if condition",
                "    or",
                "      and",
                "        chance 1%",
                "        chance 2%",
                "      chance 3%");
        }

        // Без скобок вложенный узел читался бы иначе - он под строкой
        [TestCase("[[turns left] - [[turns left] - 1]]", "set turns left to turns left - number", "turns left - 1")]
        [TestCase("[[[turns left] - 1] - 2]", "set turns left to turns left - 1 - 2", null)]
        public void NestedArithmetic_GroupingIsVisible(string value, string expected, string under)
        {
            var row = CreateCommand($"set turns left to {value}").Rows[0];

            Assert.AreEqual(expected, row.Text);
            Assert.AreEqual(under, row.Groups.FirstOrDefault()?.Blocks[0].Text);
        }

        // Разные выражения - разные строки
        [TestCase("[random number from 1 to 3] - 1", "random number from 1 to [3 - 1]")]
        [TestCase("1 - [random number from 1 to [3 - 2]]", "[1 - [random number from 1 to 3]] - 2")]
        [TestCase("[turns left] - [[turns left] - 1]", "[[turns left] - [turns left]] - 1")]
        [TestCase("[turns left] + [[turns left] - 1]", "[[turns left] + [turns left]] - 1")]
        public void DifferentNumbers_LookDifferent(string a, string b)
        {
            AssertLookDifferent($"S:\n    set turns left to [{a}]\n", $"S:\n    set turns left to [{b}]\n");
        }

        [TestCase("[[hero] exists] and [[chance 1%] or [chance 2%]]", "[[[hero] exists] and [chance 1%]] or [chance 2%]")]
        [TestCase("not [[[hero] exists] and [chance 1%]]", "[not [[hero] exists]] and [chance 1%]")]
        [TestCase("not [$met_lucia == true]", "[not $met_lucia] == true")]
        public void DifferentConditions_LookDifferent(string a, string b)
        {
            AssertLookDifferent($"S:\n    if [{a}]\n        end turn\n", $"S:\n    if [{b}]\n        end turn\n");
        }

        [TestCase(
            "[field slots] or [[free slots] except [slot of [hero]]]",
            "[[field slots] or [free slots]] except [slot of [hero]]")]
        [TestCase(
            "[[field slots] except [free slots]] or [slot of [hero]]",
            "[field slots] except [[free slots] or [slot of [hero]]]")]
        public void DifferentSets_LookDifferent(string a, string b)
        {
            AssertLookDifferent($"AllowedMoves -> [{a}]\n", $"AllowedMoves -> [{b}]\n");
        }

        private static void AssertLookDifferent(string a, string b)
        {
            var documentA = ScriptViewTestKit.Create(a);
            var documentB = ScriptViewTestKit.Create(b);
            Assert.IsEmpty(documentA.Errors);
            Assert.IsEmpty(documentB.Errors);

            Assert.AreNotEqual(ScriptViewTestKit.Dump(documentA), ScriptViewTestKit.Dump(documentB));
        }

        [Test]
        public void ArithmeticBeforeUnit_UnderRow()
        {
            AssertDump(
                "S:\n    if [chance [[turns left] + 1]%]\n        end turn\n    if [chance [turns left]%]\n        end turn\n",
                "S",
                "  if chance percent%",
                "    turns left + 1",
                "    end turn",
                "  if chance turns left%",
                "    end turn");
        }

        [Test]
        public void ExceptAmongOperands_IndentedAsWhole()
        {
            AssertDump(
                "AllowedMoves -> [[[field slots] except [slot of [hero]]] or [free slots]]\n",
                "AllowedMoves ->",
                "  or",
                "      field slots",
                "      except",
                "        slot of hero",
                "    free slots");
        }

        [Test]
        public void PlaceType_FollowsSource()
        {
            var value = CreateCommand("set $met_lucia to []").Rows[0].Segments.Last();
            Assert.AreEqual(typeof(bool), value.Place.Type.ResultType);

            var equal = CreateCommand("if [[hero] == [active card]]").Rows[0].Segments;
            Assert.AreEqual(ScriptValueKind.Value, equal[1].Place.Type.Kind, "the source itself");
            Assert.AreEqual(typeof(Entity), equal[3].Place.Type.ResultType);
        }

        [Test]
        public void Groups_KindAndPlace()
        {
            var document = ScriptViewTestKit.Create(
                Lines(
                    "AllowedMoves -> [[field slots] or [free slots]]",
                    "",
                    "S:",
                    "    if [[[hero] exists] and [chance 1%]]",
                    "        end turn"));

            var property = document.Sections[0].Group;
            Assert.AreEqual(ScriptGroupKind.Value, property.Kind);
            Assert.AreSame(document.File.Properties[0].Value, property.Place.GetValue());
            Assert.AreEqual(property.Place, property.Blocks[0].Place);

            var section = document.Sections[1].Group;
            Assert.AreEqual(ScriptGroupKind.Commands, section.Kind);
            Assert.AreSame(document.File.Sections[0].Commands, section.Place.GetValue());
            Assert.IsNull(section.Place.Index);

            var groups = section.Blocks[0].Rows[0].Groups;
            Assert.That(
                groups.Select(group => group.Kind),
                Is.EqualTo(new[] { ScriptGroupKind.Value, ScriptGroupKind.Commands }));
            Assert.AreSame(((Branch)section.Blocks[0].Command).OnTrue, groups[1].Place.GetValue());
            Assert.AreEqual(ScriptGroupKind.Operands, groups[0].Blocks[0].Rows[0].Groups[0].Kind);
        }

        [Test]
        public void Segments_KindAndPlace()
        {
            var block = CreateCommand("move [card under [active card]] to [hand]");

            var segments = block.Rows[0].Segments;
            Assert.That(
                segments.Select(item => (item.Kind, item.Text)),
                Is.EqualTo(new[]
                {
                    (ScriptSegmentKind.Word, "move"),
                    (ScriptSegmentKind.Word, "card under"),
                    (ScriptSegmentKind.Card, "active card"),
                    (ScriptSegmentKind.Word, "to"),
                    (ScriptSegmentKind.Slot, "hand"),
                }));
            Assert.IsNull(segments[0].Place, "words of the command");
            Assert.AreSame(block.Command, segments[1].Place.Parent);
            Assert.AreEqual("Card", segments[1].Place.Param.Name);
            Assert.AreSame(segments[1].Place.GetNode(), segments[2].Place.Parent, "the parameter of the nested node");
            Assert.AreEqual("Slot", segments[4].Place.Param.Name);
            Assert.IsNotEmpty(segments[4].Place.Type.Candidates);
        }

        [Test]
        public void Compare_WithoutWords_NodeIsContainerOfItsParams()
        {
            var block = CreateCommand("if [[turns left] <= 0]");

            var segments = block.Rows[0].Segments;
            Assert.That(segments.Select(item => item.Text), Is.EqualTo(new[] { "if", "turns left", "≤", "0" }));
            var condition = ((Branch)block.Command).Condition;
            foreach (var segment in segments.Skip(1))
            {
                Assert.AreSame(condition, segment.Place.Parent);
                Assert.AreSame(condition, segment.Place.Container.GetNode());
            }
        }

        [Test]
        public void Variable_OwnerHasItsOwnPlace()
        {
            var row = CreateCommand("add -1 to [active card].charges").Rows[0];

            Assert.AreEqual("add -1 to active card.charges", row.Text);
            var owner = row.Segments[3];
            var variable = row.Segments[4];
            Assert.AreEqual(ScriptSegmentKind.Card, owner.Kind);
            Assert.AreEqual(ScriptSegmentKind.Variable, variable.Kind);
            Assert.IsTrue(owner.Place.IsVariableOwner);
            Assert.AreNotEqual(variable.Place, owner.Place);
            Assert.AreEqual(variable.Place, owner.Place.GetVariable());
            Assert.IsInstanceOf<ActiveCardEvaluator>(owner.Place.GetNode());
        }

        [Test]
        public void ExceptChain_LeftOperandsAbove()
        {
            var block = ScriptViewTestKit
                .Create("AllowedMoves -> [[[field slots] except [free slots]] except [slot of [hero]]]\n")
                .Sections[0]
                .Group
                .Blocks
                .Single();

            Assert.AreEqual("except", block.Text);
            Assert.AreEqual("except", block.Lead.Text);
            Assert.AreEqual("field slots", block.Lead.Lead.Text);
            Assert.AreEqual("slot of hero", block.Rows[0].Groups[0].Blocks[0].Text);
            Assert.AreEqual(5, block.LineCount);
        }

        [Test]
        public void LineCount_WithElse_WithoutTitle()
        {
            var document = ScriptViewTestKit.Create(
                Lines(
                    "S:",
                    "    /// Title",
                    "    if [chance 1%]",
                    "        end turn",
                    "    else",
                    "        end turn",
                    "        return"));

            Assert.AreEqual(5, document.Sections[0].LineCount);
        }

#endregion


#region Errors

        [Test]
        public void Unset_NamedAndFound_IfWithBothBranches()
        {
            var document = ScriptViewTestKit.Create(
                Lines(
                    "S:",
                    "    end turn",
                    "    if []",
                    "        move [] to [hand]",
                    "    else",
                    "        set turns left to []"));

            Assert.AreEqual(
                Lines("S", "  end turn", "  if condition", "    move card to hand", "  else", "    set turns left to turns"),
                ScriptViewTestKit.Dump(document));
            Assert.AreEqual(3, document.Errors.Count);
            var row = document.FindFirstError();
            Assert.AreEqual("if condition", row.Text);
            Assert.AreEqual(ScriptSegmentKind.Unset, row.Segments[1].Kind);
            Assert.AreEqual("Condition", row.Segments[1].Place.Param.Name);
        }

        [Test]
        public void Unset_OperandAndVariableOwner()
        {
            var document = ScriptViewTestKit.Create(
                Lines("AllowedMoves -> [slots of [[cards tagged Monster] or []]]", "", "S:", "    add 1 to [].charges"));

            var operand = document.FindFirstError();
            Assert.AreEqual("cards", operand.Text);
            Assert.IsTrue(operand.Block.Place.IsUnset);

            var owner = document.Sections[1].Group.Blocks[0].Rows[0].Segments[3];
            Assert.AreEqual((ScriptSegmentKind.Unset, "card"), (owner.Kind, owner.Text));
        }

        [Test]
        public void UnsetProperty_AnySlot_OnlyWhereItIsNotAnError()
        {
            var document = ScriptViewTestKit.Create("AllowedMoves -> []\nSpawnSlot -> []\n");

            Assert.AreEqual(1, document.Errors.Count);
            Assert.AreEqual(ScriptSegmentKind.AnySlot, document.Sections[0].Group.Blocks[0].Rows[0].Segments[0].Kind);
            Assert.AreEqual("any slot", document.Sections[0].Group.Blocks[0].Text);
            Assert.AreSame(document.Sections[1].Group.Blocks[0], document.FindFirstError().Block);
        }

        [Test]
        public void BrokenLine_OnItsPlace_OthersAsUsual()
        {
            var document = ScriptViewTestKit.Create(
                Lines(
                    "AllowedMoves -> [slots",
                    "",
                    "S:",
                    "    if [chance 50%]",
                    "        mvoe [active card]",
                    "            end turn",
                    "    else",
                    "        end turn"));

            Assert.IsNull(document.Blocker);
            Assert.AreEqual(
                Lines(
                    "AllowedMoves ->",
                    "  AllowedMoves -> [slots",
                    "S",
                    "  if chance 50%",
                    "    mvoe [active card]",
                    "    end turn",
                    "  else",
                    "    end turn"),
                ScriptViewTestKit.Dump(document));
            var broken = document.Sections[1].Group.Blocks[0].Rows[0].Groups[0].Blocks[0];
            Assert.IsTrue(broken.IsBroken);
            Assert.AreEqual(2, broken.LineCount);
            Assert.AreEqual(5, broken.Errors[0].Line);
            Assert.IsTrue(document.Sections[0].Group.Blocks[0].IsBroken);
        }

        [Test]
        public void StructureError_OnlyText()
        {
            const string text = "S:\n    end turn\nend turn\n";

            var document = ScriptViewTestKit.Create(text);

            Assert.IsNotNull(document.Blocker);
            Assert.IsEmpty(document.Sections);
            Assert.AreEqual(text, document.Text);
            Assert.AreEqual(3, document.Errors.Single().Line);
        }

        [Test]
        public void LanguageBlocker_OnlyText()
        {
            var language = new ScriptProjectLanguage(ScriptViewTestKit.Language.Parser, blocker: "why");

            var document = ScriptDocument.Create(language, "test", ScriptFileKind.Script, "S:\n    end turn\n");

            Assert.AreEqual("why", document.Blocker);
            Assert.IsEmpty(document.Sections);
        }

#endregion
    }
}
