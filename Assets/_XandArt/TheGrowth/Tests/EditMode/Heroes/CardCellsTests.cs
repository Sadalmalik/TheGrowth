using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Graphs;
using TheGrowth.Model.Cards;
using TheGrowth.Model.Graphs;
using TheGrowth.Model.Locations;
using TheGrowth.Model.Shapes;
using TheGrowth.Model.Slots;
using TheGrowth.Tests.EditMode.Cards;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TheGrowth.Tests.EditMode.Heroes
{
    /// <summary>
    /// Клетки карт контента с размерами в клетках: на графе <c>TestLocation</c> с настройками поля проекта - те же, что на ровной
    /// сетке с другим шагом, в пределах <see cref="Radius"/> клеток от героя. Сами размеры - баланс, здесь не проверяются. На
    /// всех клетках, кроме клетки героя, - по карте. Наборы - строками сверху вниз (+Z): <c>o</c> - герой, <c>@</c> - герой, и
    /// его клетка в наборе, <c>#</c> - клетка набора.
    /// </summary>
    public sealed class CardCellsTests
    {
        private const string LocationPath = CardTestKit.ContentFolder + "/Locations/TestLocation.asset";
        private const int Radius = 3;

        [TestCase("Heroes/Alfredo")]
        [TestCase("Heroes/Lucia")]
        [TestCase("Heroes/Stefan")]
        [TestCase("Abilities/Teleport")]
        [TestCase("Abilities/Confuse")]
        [TestCase("Abilities/Revolver")]
        [TestCase("Abilities/Talisman")]
        public void AllowedMoves_SameAsOnOtherGrid(string path)
        {
            var expected = GetMoves(path, isTestLocation: false);

            Assert.AreEqual(expected, GetMoves(path, isTestLocation: true));
        }

        [UnityTest]
        public IEnumerator RevealedAround_SameAsOnOtherGrid(
            [Values("Heroes/Alfredo", "Heroes/Lucia", "Heroes/Stefan")] string path)
        {
            var revealed = new List<string>();
            foreach (bool isTestLocation in new[] { false, true })
            {
                using var board = new Board(path, isTestLocation);
                var hero = board.PlaceCards();
                yield return CardSession.WaitComplete(board.Cards.Cards.InvokeHook(hero, CardHooks.OnPlacedFirstTime));

                var cells = board.Field.Cells.Where(
                    cell => cell.Entities.Any(card => card != hero && CardSession.IsFaceUp(card)));
                revealed.Add(board.Print(cells));
            }

            Assert.AreEqual(revealed[0], revealed[1]);
        }

        [TestCase("Heroes/Alfredo")]
        [TestCase("Heroes/Lucia")]
        [TestCase("Heroes/Stefan")]
        public void HeroMoves_NextCells(string path)
        {
            Assert.AreEqual(".#./#o#/.#.", GetMoves(path, isTestLocation: true));
        }

        private static string GetMoves(string path, bool isTestLocation)
        {
            using var board = new Board(path, isTestLocation);
            var card = board.PlaceCards();
            Assert.IsTrue(board.Cards.Cards.TryEvaluate<SlotSet>(card, CardProperties.AllowedMoves, out SlotSet moves));
            return board.Print(moves);
        }

        private static bool IsSurrounded(FieldSlots field, Slot center, Vector2 cellSize)
        {
            var side = Radius * 2 + 1;
            var points = field.Cells
                .Select(cell => GetOffset(cell, center, cellSize))
                .Where(offset => (offset - Vector2Int.RoundToInt(offset)).magnitude < PrimitiveShape.CellTolerance)
                .Select(Vector2Int.RoundToInt)
                .Where(point => GetExtent(point) <= Radius);
            return points.Distinct().Count() == side * side;
        }

        // Смещение клетки от center в клетках
        private static Vector2 GetOffset(Slot cell, Slot center, Vector2 cellSize)
        {
            return (FieldSlots.GetPlanePosition(cell) - FieldSlots.GetPlanePosition(center)) / cellSize;
        }

        private static int GetExtent(Vector2Int point)
        {
            return Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.y));
        }

        private static string Dump(HashSet<Vector2Int> points)
        {
            var radius = points.Max(GetExtent);
            var side = Enumerable.Range(-radius, radius * 2 + 1).ToArray();
            var rows = side.Select(row => string.Concat(side.Select(x => GetSymbol(points, new Vector2Int(x, -row)))));
            return string.Join("/", rows);
        }

        private static char GetSymbol(HashSet<Vector2Int> points, Vector2Int point)
        {
            bool isInside = points.Contains(point);
            if (point == Vector2Int.zero)
                return isInside ? '@' : 'o';

            return isInside ? '#' : '.';
        }

        // Поле с картами вокруг карты контента: граф TestLocation или ровная сетка с другим шагом
        private sealed class Board : IDisposable
        {
            private readonly CardTestKit m_Kit = new CardTestKit(9, 3f, 3.5f);
            private readonly FieldConfig m_Config;
            private readonly EntityModel m_Model;
            private readonly bool m_IsHero;
            private Slot m_Center;

            public Board(string path, bool isTestLocation)
            {
                m_Config = isTestLocation
                    ? AssetDatabase.LoadAssetAtPath<FieldConfig>(GraphSceneSetup.FieldConfigPath)
                    : m_Kit.AddFieldConfig(new Vector2(1.5f, 1.75f), gridStep: 2f);
                Assert.IsNotNull(m_Config, GraphSceneSetup.FieldConfigPath);
                if (isTestLocation)
                    m_Kit.Add(m_Config);

                m_Model = m_Kit.ContentModel($"Entities/{path}.asset");
                m_IsHero = path.StartsWith("Heroes/", StringComparison.Ordinal);
                Cards = new CardSession(m_Kit);
                if (!isTestLocation)
                    return;

                var location = AssetDatabase.LoadAssetAtPath<LocationModel>(LocationPath);
                Assert.IsNotNull(location, LocationPath);
                Cards.Slots.DestroyExpedition();
                Cards.Slots.CreateExpedition(location);
            }

            public CardSession Cards { get; }

            public FieldSlots Field => Cards.Slots.Expedition.Field;

            // Карта - герой посреди поля или способность в руке, герой тогда - тестовый
            public Entity PlaceCards()
            {
                m_Center = Field.Cells.FirstOrDefault(cell => IsSurrounded(Field, cell, m_Config.CellSize));
                if (m_Center == null)
                    Assert.Ignore($"no cell has all the neighbours within {Radius} cells");

                foreach (var cell in Field.Cells.Where(cell => cell != m_Center))
                    Cards.Place(m_Kit.Herb, cell, faceUp: false);

                var hero = Cards.PlaceHero(m_IsHero ? m_Model : m_Kit.Hero, m_Center.GraphSlot.Id);
                return m_IsHero ? hero : Cards.Slots.Create(m_Model, Cards.Slots.Expedition.Hand);
            }

            // Клетки набора в пределах Radius от героя
            public string Print(IEnumerable<Slot> cells)
            {
                var points = cells
                    .Select(cell => Vector2Int.RoundToInt(GetOffset(cell, m_Center, m_Config.CellSize)))
                    .Where(point => GetExtent(point) <= Radius)
                    .ToHashSet();
                Assert.IsNotEmpty(points);
                return Dump(points);
            }

            public void Dispose()
            {
                Cards.Dispose();
                m_Kit.Dispose();
            }
        }
    }
}
