using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using TheGrowth.EditorTools.Scripting;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Graphs;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Controls;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TheGrowth.Tests.EditMode.Scripting
{
    /// <summary>
    /// Превью фигуры: сетка строками сверху вниз (<c>#</c> - в фигуре, <c>o</c> - карта, у элемента <c>@</c> - карта в фигуре),
    /// те же клетки, что в игре, выбор узлов для выделения, выражения без превью, размеры элемента, превью в редакторе скрипта.
    /// </summary>
    public sealed class ShapePreviewTests
    {
        private const string Cross = "...../..#../.#o#./..#../.....";
        private const string Lines = "slots in [[line 0 2.25m] or [line 90 3m]] around [active card]";
        private const string Rhombus = "...#.../..###../.#####./###o###/.#####./..###../...#...";

        private CardTestKit m_Kit;
        private ShapePreviewBuilder m_Builder;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit(5, 1.5f, 2f);
            m_Kit.AddFieldConfig(FieldConfig.DefaultCardSize, gridStep: 1f);

            // Набор подменяет размер карты редактора на 1 x 1
            m_Kit.Graphs.CardSize(FieldConfig.DefaultCardSize);
            m_Builder = CreateBuilder(gridStep: 1f);
        }

        [TearDown]
        public void TearDown()
        {
            m_Kit.Dispose();
        }

        private static ShapePreviewBuilder CreateBuilder(float gridStep)
        {
            var metrics = FieldMetrics.FromStep(FieldConfig.DefaultCardSize, gridStep);
            return new ShapePreviewBuilder(CardTestKit.Language, metrics);
        }

        private ScriptFile Parse(string text, bool hasErrors = false)
        {
            var parsed = m_Kit.Parser().Parse("test", ScriptFileKind.Script, text);
            Assert.AreEqual(hasErrors, parsed.HasErrors, parsed.ToString());
            return parsed.File;
        }

        private object ParseSlots(string slots, bool hasErrors = false)
        {
            var file = Parse($"Start:\n    trace slots [{slots}]\n", hasErrors);
            return ((TraceSlotsCommand)file.Sections[0].Commands[0]).Slots;
        }

        private ShapePreview Build(string slots)
        {
            return m_Builder.Build(ParseSlots(slots));
        }

        private static string Dump(ShapePreview preview)
        {
            if (preview == null)
                return null;

            var side = Enumerable.Range(0, preview.Size).ToArray();
            var rows = side.Select(row => string.Concat(side.Select(column => GetSymbol(preview, column, row))));
            return string.Join("/", rows);
        }

        private static char GetSymbol(ShapePreview preview, int column, int row)
        {
            if (column == preview.Center && row == preview.Center)
                return 'o';

            return preview.Contains(column, row) ? '#' : '.';
        }

#region Content

        [TestCase("Heroes/Alfredo")]
        [TestCase("Heroes/Lucia")]
        [TestCase("Abilities/Teleport")]
        [TestCase("Abilities/Vision")]
        public void Content_AllowedMoves_HavePreview(string path)
        {
            var text = File.ReadAllText($"{ContentRegistryBuilder.ContentRoot}/Content/Entities/{path}.script");
            var document = ScriptViewTestKit.Create(text);

            Assert.IsNotNull(document.Sections.Single(section => section.Name == "AllowedMoves").Preview);
        }

#endregion


#region Cells

        [TestCase("[line 0 2.25m] or [line 90 3m]", Cross)]
        [TestCase("square 2.47m rotated 45 scaled 1.5 2", Rhombus)]
        [TestCase("square 2.5m scaled 1.5 2", "#####/#####/##o##/#####/#####")]
        [TestCase("ray 90 4m", "..#../..#../..o../...../.....")]
        [TestCase("rhombus 3 cells", Rhombus)]
        [TestCase("ray 45 3 cells", "......#/.....#./....#../...o.../......./......./.......")]
        [TestCase("[line 0 1 cells] or [line 90 1 cells]", Cross)]
        [TestCase("[square 2 cells] except [circle 3m]", "#####/#...#/..o../#...#/#####")]
        public void Shape_Cells(string shape, string expected)
        {
            Assert.AreEqual(expected, Dump(Build($"slots in [{shape}] around [hero]")));
        }

        [Test]
        public void Step_ChangesCells()
        {
            var builder = CreateBuilder(gridStep: 1.4f);

            var preview = builder.Build(ParseSlots("slots in [square 2.47m rotated 45 scaled 1.5 2] around [hero]"));

            Assert.AreEqual("..#../.###./##o##/.###./..#..", Dump(preview));
            Assert.AreEqual("2.1 × 2.8 m", new ShapePreviewView(preview).Query<Label>().ToList()[1].text);
        }

        [Test]
        public void Step_SameCellsForSizeInCells()
        {
            var builder = CreateBuilder(gridStep: 1.4f);

            Assert.AreEqual(Rhombus, Dump(builder.Build(ParseSlots("slots in [rhombus 3 cells] around [hero]"))));
        }

        [Test]
        public void LineWidth_FromCardSize()
        {
            var metrics = new FieldMetrics(new Vector2(4.2f, 2f), FieldConfig.DefaultCardSize);
            var builder = new ShapePreviewBuilder(CardTestKit.Language, metrics);

            var preview = builder.Build(ParseSlots("slots in [line 0 1.5m] around [hero]"));

            Assert.AreEqual("...../.###./.#o#./.###./.....", Dump(preview));
        }

        [TestCase("slots in [circle 2.5m] around [active card]")]
        [TestCase("slots in [ray 90 4m] around [active card]")]
        [TestCase("slots in [ray 45 5m] around [active card]")]
        [TestCase("slots in [line 0 1.5m] around [active card]")]
        [TestCase("slots in [square 2.47m rotated 45 scaled 1.5 2] around [active card]")]
        [TestCase("slots in [[circle 4m] except [square 1m scaled 1.5 2]] around [active card]")]
        [TestCase("slots in [rhombus 3 cells] around [active card]")]
        [TestCase("slots in [ray 45 3 cells] around [active card]")]
        [TestCase("slots in [square 1 cells rotated 45 scaled 1 2] around [active card]")]
        [TestCase("slots in [[square 2 cells] except [circle 3m]] around [active card]")]
        [TestCase("slots around [active card] within 2")]
        [TestCase("[slots in [rhombus 1 cells] around [active card]] except [slot of [active card]]")]
        [TestCase("[slots around [active card] within 1] or [slot of [active card]]")]
        [TestCase("[slot of [active card]] and [slots in [rhombus 1 cells] around [active card]]")]
        [TestCase("[slots in [square 2.5m scaled 1.5 2] around [active card]] except [slots around [active card] within 2]")]
        [TestCase("[slots around [active card] within 1] or [slots in [ray 0 3m] around [active card]]")]
        [TestCase("[slots in [square 1m scaled 1.5 2] around [active card]] and [slots in [ray 0 3m] around [active card]]")]
        public void Cells_SameAsInGame(string slots)
        {
            var preview = Build(slots);
            using var cards = new CardSession(m_Kit);
            var card = cards.Place(m_Kit.Plain, "c3");
            var trace = cards.RunTrace(card, $"trace slots [{slots}]");

            // Клетки поля теста: строки a..e сверху вниз, столбцы 1..5; карта в c3
            var cells = new List<string>();
            for (var row = 0; row < 5; row++)
            {
                for (var column = 0; column < 5; column++)
                {
                    var offset = preview.Center - 2;
                    if (preview.Contains(column + offset, row + offset))
                        cells.Add($"{"abcde"[row]}{column + 1}");
                }
            }

            var traced = trace.Single().Substring("slots: ".Length).Split(',');
            Assert.That(cells, Is.EquivalentTo(traced));
            Assert.IsNotEmpty(cells);
        }

        [Test]
        public void Steps_Rhombus()
        {
            Assert.AreEqual(Rhombus, Dump(Build("slots around [hero] within 3")));
        }

        [Test]
        public void GridSize_FitsFigure_CroppedAtLargest()
        {
            Assert.AreEqual(5, Build("slots in [circle 2m] around [hero]").Size, "smallest");
            Assert.AreEqual(9, Build("slots in [line 0 6m] around [hero]").Size, "4 cells to each side");

            var largest = Build("slots in [line 0 15m] around [hero]");
            Assert.AreEqual(21, largest.Size);
            Assert.IsFalse(largest.IsCropped, "10 cells fit");

            var cropped = Build("slots in [line 0 100m] around [hero]");
            Assert.AreEqual(21, cropped.Size);
            Assert.IsTrue(cropped.IsCropped);
        }

        [TestCase("slots in [[circle 100m] except [circle 50m]] around [hero]", TestName = "Empty_TooFar")]
        [TestCase("slots in [[line 0 16.5m] except [line 0 15m]] around [hero]", TestName = "Empty_NextToLargestGrid")]
        [TestCase("[slots in [circle 1m] around [hero]] except [slot of [hero]]", TestName = "Empty_CardCellRemoved")]
        [TestCase("slots around [hero] within 0", TestName = "Empty_NoSteps")]
        public void Empty(string slots)
        {
            var preview = Build(slots);

            Assert.IsTrue(preview.IsEmpty);
            Assert.AreEqual("...../...../..o../...../.....", Dump(preview));
            Assert.AreEqual("no cells within 10", new ShapePreviewView(preview).Q<Label>().text);
        }

        [Test]
        public void OnlyCardCell_IsNotEmpty()
        {
            var preview = Build("slots in [circle 1m] around [hero]");

            Assert.IsFalse(preview.IsEmpty);
            Assert.AreEqual(5, preview.Size);
            Assert.IsTrue(preview.Contains(preview.Center, preview.Center));
            Assert.AreEqual("shape", new ShapePreviewView(preview).Q<Label>().text);
        }

        // slot of другой карты - условие: где она, без игры не узнать
        [TestCase("slots in [rhombus 1 cells] around [hero]", true)]
        [TestCase("[slots in [rhombus 1 cells] around [hero]] except [slot of [hero]]", false)]
        [TestCase("[slots in [rhombus 1 cells] around [hero]] except [[free slots] or [slot of [hero]]]", false)]
        [TestCase("[slots in [rhombus 1 cells] around [hero]] except [slot of [active card]]", true)]
        [TestCase("[[slot of [hero]] or [free slots]] or [slots around [hero] within 1]", true)]
        [TestCase("[slot of [hero]] or [[free slots] or [slots around [hero] within 1]]", true)]
        public void SlotOf_CardCell(string slots, bool isInside)
        {
            var preview = Build(slots);

            Assert.AreEqual(Cross, Dump(preview));
            Assert.AreEqual(isInside, preview.Contains(preview.Center, preview.Center));
        }

        [TestCase("[slots in [rhombus 1 cells] around [hero]] and [[slot of [hero]] and [free slots]]")]
        [TestCase("[[slots in [rhombus 1 cells] around [hero]] and [slot of [hero]]] and [free slots]")]
        [TestCase("[slot of [hero]] except [slots around [hero] within 1]")]
        public void SlotOf_OnlyCardCell(string slots)
        {
            var preview = Build(slots);

            Assert.AreEqual("...../...../..o../...../.....", Dump(preview));
            Assert.IsTrue(preview.Contains(preview.Center, preview.Center));
        }

#endregion


#region Search

        [TestCase("slots of [cards in [slots around [hero] within 1]]")]
        [TestCase("[free slots] and [slots around [hero] within 1]")]
        [TestCase(
            "[slots around [hero] within 1] except [[slot of [hero]] or [[slots of [cards tagged Monster]] or [free slots]]]")]
        [TestCase("[slots around [hero] within 1] except [slots of [[cards tagged Monster] and [cards tagged Exit]]]")]
        public void ConditionsOnCards_Skipped(string slots)
        {
            Assert.AreEqual(Cross, Dump(Build(slots)));
        }

        // Квадрат 5 x 5 без креста
        [TestCase("[slots in [square 2.5m scaled 1.5 2] around [hero]] except [slots around [hero] within 1]")]
        [TestCase("[slots in [square 2.5m scaled 1.5 2] around [hero]] except [[free slots] or [slots around [hero] within 1]]")]
        [TestCase(
            "[[slots in [square 2.5m scaled 1.5 2] around [hero]] except [free slots]] except [slots around [hero] within 1]")]
        public void Except_FigureRemoved(string slots)
        {
            Assert.AreEqual("#####/##.##/#.o.#/##.##/#####", Dump(Build(slots)));
        }

        [TestCase("[[slots in [ray 0 1.5m] around [hero]] or [free slots]] or [slots in [ray 180 1.5m] around [hero]]")]
        [TestCase("[slots in [ray 0 1.5m] around [hero]] or [[free slots] or [slots in [ray 180 1.5m] around [hero]]]")]
        public void Chain_AnyNesting(string slots)
        {
            var preview = Build(slots);

            Assert.AreEqual("...../...../.#o#./...../.....", Dump(preview));
            Assert.That(preview.Nodes.Select(node => node.GetType()), Is.EqualTo(new[] { typeof(RayNode), typeof(RayNode) }));
        }

        [Test]
        public void Nodes_ForHighlight()
        {
            Assert.That(
                Build("[slots in [[circle 1m] or [circle 2m]] around [hero]] except [free slots]").Nodes.Single(),
                Is.InstanceOf<ShapesOr>(),
                "the whole shape, not the slots");

            var nodes = Build("[slots around [hero] within 2] except [slots in [circle 2m] around [hero]]").Nodes;
            Assert.That(
                nodes.Select(node => node.GetType()),
                Is.EqualTo(new[] { typeof(SlotsAroundEvaluator), typeof(CircleNode) }));
        }

#endregion


#region No preview

        [TestCase("free slots", TestName = "NoPreview_NoFigure")]
        [TestCase("slot of [hero]", TestName = "NoPreview_OnlySlotOf")]
        [TestCase("slots in [circle -1m] around [hero]", TestName = "NoPreview_NegativeRadius")]
        [TestCase("slots in [square 1m scaled 0 1] around [hero]", TestName = "NoPreview_ZeroScale")]
        [TestCase("slots around [hero] within [random number from 1 to 3]", TestName = "NoPreview_RandomSteps")]
        [TestCase("slots around [hero] within [turns left]", TestName = "NoPreview_StepsFromGame")]
        [TestCase(
            "[slots around [hero] within 1] or [slots around [active card] within 1]",
            TestName = "NoPreview_DifferentCenters")]
        [TestCase("[free slots] except [slots around [hero] within 1]", TestName = "NoPreview_RemovedFromCondition")]
        [TestCase(
            "[slots around [hero] within 2] except [[slots around [hero] within 1] and [free slots]]",
            TestName = "NoPreview_RemovedWithCondition")]
        [TestCase(
            "[slots around [hero] within 2] except [slots of [cards in [slots around [hero] within 1]]]",
            TestName = "NoPreview_RemovedWithCards")]
        [TestCase("nearest of [slots around [active card] within 1] to [hero]", TestName = "NoPreview_NearestOf")]
        [TestCase(
            "slots of [[cards in [slots around [hero] within 1]] except [cards tagged Monster]]",
            TestName = "NoPreview_UnknownNode")]
        [TestCase(
            "[slots around [hero] within 1] or [slot of [random card of [cards in [slots around [hero] within 2]]]]",
            TestName = "NoPreview_UnknownNodeInOperand")]
        public void NoPreview(string slots)
        {
            // Ошибка в консоли провалила бы тест
            Assert.IsNull(Build(slots));
        }

        [TestCase("slots in [] around [hero]")]
        [TestCase("slots in [circle []m] around [hero]")]
        [TestCase("slots in [circle 1 []] around [hero]")]
        [TestCase("slots in [square 1m rotated []] around [hero]")]
        [TestCase("slots in [[circle 1m] or []] around [hero]")]
        [TestCase("slots in [circle 1m] around []")]
        [TestCase("[slot of [hero]] or [slots in [circle 1m] around []]")]
        [TestCase("slots around [hero] within []")]
        [TestCase("[slots around [hero] within 1] or []")]
        [TestCase("[slots around [hero] within 1] except []")]
        public void NoPreview_UnsetParam(string slots)
        {
            var value = ParseSlots(slots, hasErrors: true);

            Assert.IsNotNull(value);
            Assert.IsNull(m_Builder.Build(value));
        }

        [Test]
        public void NoPreview_NoExpression()
        {
            Assert.IsNull(m_Builder.Build(null));
        }

#endregion


#region View

        [TestCase("slots around [hero] within 1", 'o')]
        [TestCase("[slots around [hero] within 1] or [slot of [hero]]", '@')]
        public void View_CellsAsInPreview(string slots, char cardCell)
        {
            var view = new ShapePreviewView(Build(slots));

            var symbols = string.Concat(GetCells(view).Select(cell => GetSymbol(cell)));
            Assert.AreEqual(Cross.Replace("/", string.Empty).Replace('o', cardCell), symbols);
            Assert.That(view.Query<Label>().ToList().Select(label => label.text), Is.EqualTo(new[] { "slots", "1.5 × 2 m" }));
        }

        // Клеток по стороне - 5, 9, 21, у миниатюры - 5, 7, 21: с 7 клеток в ней нет места для заливки внутри рамки
        [TestCase(2, false, 3f)]
        [TestCase(4, false, 2f)]
        [TestCase(10, false, 1f)]
        [TestCase(2, true, 1f)]
        [TestCase(3, true, 0f)]
        [TestCase(10, true, 0f)]
        public void View_CardCell_FrameInsideCell(int radius, bool isMiniature, float frame)
        {
            var cells = GetCells(new ShapeGridView(Build($"slots in [square {radius} cells] around [hero]"), isMiniature));
            var side = radius * 2 + 1;
            Assert.AreEqual(side * side, cells.Count);
            var center = cells.Count / 2;
            var card = cells[center];
            var left = GetRect(cells[center - 1]);
            var right = GetRect(cells[center + 1]);
            var above = GetRect(cells[center - side]);
            var below = GetRect(cells[center + side]);
            var rect = GetRect(card);

            Assert.AreEqual(left.size, rect.size);
            Assert.AreEqual((left.center + right.center) / 2f, rect.center);
            Assert.AreEqual((above.center + below.center) / 2f, rect.center);

            Assert.AreEqual(frame, card.style.borderLeftWidth.value);
            Assert.AreEqual(frame, card.style.borderTopWidth.value);
            Assert.AreEqual(frame == 0f, card.ClassListContains("shape-grid__cell--solid"));
            Assert.Greater(Mathf.Min(rect.width, rect.height), frame * 2f, "the fill is visible inside the frame");
        }

        private static Rect GetRect(VisualElement cell)
        {
            var style = cell.style;
            return new Rect(style.left.value.value, style.top.value.value, style.width.value.value, style.height.value.value);
        }

        [UnityTest]
        public IEnumerator View_CardCell_FillAsOthers_FrameOwnColor()
        {
            var inside = new ShapeGridView(Build("slots in [square 1 cells] around [hero]"));
            var outside = new ShapeGridView(Build("[slots in [square 1 cells] around [hero]] except [slot of [hero]]"));
            var solid = new ShapeGridView(Build("slots in [square 4 cells] around [hero]"), isMiniature: true);
            var root = new VisualElement();
            root.Add(inside);
            root.Add(outside);
            root.Add(solid);
            var window = ControlsTestKit.OpenWindow(root);
            try
            {
                yield return ControlsTestKit.WaitFor(() => ControlsTestKit.IsLaidOut(solid));

                // Клетки 5 x 5: угловая - вне фигуры, 11 - слева от карты, 12 - карта
                var cells = GetCells(inside);
                var empty = cells[0].resolvedStyle.backgroundColor;
                var filled = cells[11].resolvedStyle.backgroundColor;
                var cardInside = cells[12].resolvedStyle;
                var cardOutside = GetCells(outside)[12].resolvedStyle;
                Assert.AreNotEqual(empty, filled);
                Assert.AreEqual(filled, cardInside.backgroundColor);
                Assert.AreEqual(empty, cardOutside.backgroundColor);

                var frame = cardOutside.borderTopColor;
                Assert.That(frame, Is.Not.EqualTo(empty).And.Not.EqualTo(filled));
                Assert.AreEqual(frame, cardInside.borderTopColor);

                // Миниатюра 9 x 9: клетка карты входит в набор, но целиком цвета рамки
                Assert.AreEqual(frame, GetCells(solid)[40].resolvedStyle.backgroundColor);
            }
            finally
            {
                window.Close();
            }
        }

        private static List<VisualElement> GetCells(VisualElement grid)
        {
            return grid.Query(className: "shape-grid__cell").ToList();
        }

        [Test]
        public void View_Caption()
        {
            Assert.AreEqual("shape", new ShapePreviewView(Build("slots in [circle 2m] around [hero]")).Q<Label>().text);
            Assert.AreEqual(
                "shape, cropped",
                new ShapePreviewView(Build("slots in [circle 100m] around [hero]")).Q<Label>().text);
        }

        [TestCase(1.5f)]
        [TestCase(4.5f)]
        [TestCase(6f)]
        [TestCase(7.5f)]
        [TestCase(100f)]
        public void View_AnyGrid_FitsPlace(float length)
        {
            var text = length.ToString(CultureInfo.InvariantCulture);
            var preview = Build($"slots in [line 0 {text}m] around [hero]");

            Assert.That(new ShapeGridView(preview).style.width.value.value, Is.InRange(90f, 112f));

            // Заголовок секции - 24 px с обводкой
            Assert.That(new ShapeGridView(preview, isMiniature: true).style.height.value.value, Is.InRange(11f, 22f));
        }

        private static char GetSymbol(VisualElement cell)
        {
            bool isInside = cell.ClassListContains("shape-grid__cell--inside");
            if (cell.ClassListContains("shape-grid__cell--center"))
                return isInside ? '@' : 'o';

            return isInside ? '#' : '.';
        }

#endregion


#region Script view

        // Состояние секций живет до закрытия Unity: у каждого показа свой файл
        private static ScriptView Show(string text)
        {
            var view = new ScriptView();
            var document = ScriptViewTestKit.Create(text, $"Test_{Guid.NewGuid():N}");
            view.Show(document, ScriptViewTestKit.Language.Tags);
            return view;
        }

        [Test]
        public void Section_CollapsedMiniature_GridOnFirstExpand()
        {
            var section = Show($"/// Cross\nAllowedMoves -> [[{Lines}] except [free slots]]\n").Sections[0];
            Assert.IsNotNull(section.Summary.Q(className: "shape-grid--miniature"));
            Assert.IsNull(section.Summary.Q<Label>(), "no line count");
            Assert.AreEqual(0, section.Side.childCount);

            section.IsExpanded = true;
            section.IsExpanded = false;
            section.IsExpanded = true;

            Assert.AreEqual(1, section.Side.childCount);
            Assert.IsInstanceOf<ShapePreviewView>(section.Side[0]);
        }

        [TestCase("AllowedMoves -> [free slots]\n", TestName = "Section_NoFigure_LineCount")]
        [TestCase("AllowedMoves -> []\n", TestName = "Section_Unset_LineCount")]
        [TestCase("AllowedMoves -> [slots\n", TestName = "Section_Broken_LineCount")]
        [TestCase(
            "S:\n    for each card in [cards in [slots around [active card] within 1]]\n        reveal [iterating card]\n",
            TestName = "Section_Command_LineCount")]
        public void Section_NoPreview(string text)
        {
            var section = Show(text).Sections[0];
            section.IsExpanded = true;

            Assert.That(section.Summary.Q<Label>().text, Does.Contain("line"));
            Assert.AreEqual(0, section.Side.childCount);
            Assert.IsEmpty(GetFigures(section));
        }

        [Test]
        public void SharedBuilder_OnePerRegistry()
        {
            var registry = ScriptViewTestKit.Language.Parser.Registry;

            Assert.AreSame(ShapePreviewBuilder.GetShared(registry), ShapePreviewBuilder.GetShared(registry));
            Assert.AreNotSame(ShapePreviewBuilder.GetShared(registry), ShapePreviewBuilder.GetShared(CardTestKit.Language));
        }

        [Test]
        public void Section_EmptyPreview_LineCountAndGrid()
        {
            var section = Show("AllowedMoves -> [slots around [hero] within 0]\n").Sections[0];

            Assert.That(section.Summary.Q<Label>().text, Does.Contain("line"));
            Assert.AreEqual(1, section.Side.childCount);
        }

        [Test]
        public void Figures_Highlighted()
        {
            var shape = Show($"AllowedMoves -> [[{Lines}] except [free slots]]\n").Sections[0];
            var group = (ScriptGroupView)GetFigures(shape).Single();
            Assert.IsInstanceOf<ShapesOr>(group.Group.Blocks.Single().Place.GetNode(), "the shape with its line");

            var chain = Show(
                "AllowedMoves -> [[slots around [hero] within 1] or [[slots in [ray 0 3m] around [hero]] or [free slots]]]\n");
            var figures = GetFigures(chain.Sections[0]);
            Assert.AreEqual(2, figures.Count);
            Assert.AreEqual("slots around hero within 1", ((ScriptBlockView)figures[0]).Block.Text);
            Assert.AreEqual("ray 0 3m", ((ScriptGroupView)figures[1]).Group.Blocks.Single().Text);
        }

        [UnityTest]
        public IEnumerator Side_NarrowInspector_UnderTree()
        {
            var root = new VisualElement();
            var wide = Show($"AllowedMoves -> [{Lines}]\n");
            var narrow = Show($"AllowedMoves -> [{Lines}]\n");
            wide.style.width = 460f;
            narrow.style.width = 280f;
            root.Add(wide);
            root.Add(narrow);
            var window = ControlsTestKit.OpenWindow(root);
            try
            {
                yield return ControlsTestKit.WaitFor(() => narrow.Q(className: "script-section__body--narrow") != null);

                // Раскладка с новым классом - на следующем кадре панели
                yield return null;
                yield return ControlsTestKit.WaitFor(() => GetTree(narrow).layout.width > 240f);

                var tree = GetTree(wide).worldBound;
                var side = wide.Sections[0].Side.worldBound;
                Assert.GreaterOrEqual(side.xMin, tree.xMax);
                Assert.Less(side.yMin, tree.yMax);

                tree = GetTree(narrow).worldBound;
                side = narrow.Sections[0].Side.worldBound;
                Assert.GreaterOrEqual(side.yMin, tree.yMax);
                Assert.Greater(tree.width, 240f, "the tree takes the whole width");
                Assert.LessOrEqual(side.xMax, narrow.worldBound.xMax);
            }
            finally
            {
                window.Close();
            }
        }

        private static VisualElement GetTree(ScriptView view)
        {
            return view.Q(className: "script-section__tree");
        }

        private static List<VisualElement> GetFigures(VisualElement section)
        {
            return section.Query(className: "script-figure").ToList();
        }

#endregion
    }
}
