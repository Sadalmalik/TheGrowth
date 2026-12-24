using System;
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
            var expected = GetCells(path, isTestLocation: false, GetMoves);

            Assert.AreEqual(expected, GetCells(path, isTestLocation: true, GetMoves));
        }

        [TestCase("Heroes/Alfredo")]
        [TestCase("Heroes/Lucia")]
        [TestCase("Heroes/Stefan")]
        public void RevealedAround_SameAsOnOtherGrid(string path)
        {
            var expected = GetCells(path, isTestLocation: false, Reveal);

            Assert.AreEqual(expected, GetCells(path, isTestLocation: true, Reveal));
        }

        [TestCase("Heroes/Alfredo")]
        [TestCase("Heroes/Lucia")]
        [TestCase("Heroes/Stefan")]
        public void HeroMoves_NextCells(string path)
        {
            Assert.AreEqual(".#./#o#/.#.", GetCells(path, isTestLocation: true, GetMoves));
        }

        private static IEnumerable<Slot> GetMoves(CardSession cards, Entity card)
        {
            Assert.IsTrue(cards.Cards.TryEvaluate<SlotSet>(card, CardProperties.AllowedMoves, out SlotSet moves));
            return moves;
        }

        private static IEnumerable<Slot> Reveal(CardSession cards, Entity hero)
        {
            CardSession.Complete(cards.Cards.InvokeHook(hero, CardHooks.OnPlacedFirstTime));
            return cards.Slots.Expedition.Field.Cells.Where(
                cell => cell.Entities.Any(card => card != hero && CardSession.IsFaceUp(card)));
        }

        // Карта - герой посреди поля или способность в руке, герой тогда - тестовый
        private static string GetCells(
            string path,
            bool isTestLocation,
            Func<CardSession, Entity, IEnumerable<Slot>> getCells)
        {
            using var kit = new CardTestKit(9, 3f, 3.5f);
            var config = isTestLocation
                ? AssetDatabase.LoadAssetAtPath<FieldConfig>(GraphSceneSetup.FieldConfigPath)
                : kit.AddFieldConfig(new Vector2(1.5f, 1.75f), gridStep: 2f);
            Assert.IsNotNull(config, GraphSceneSetup.FieldConfigPath);
            if (isTestLocation)
                kit.Add(config);

            var model = kit.ContentModel($"Entities/{path}.asset");
            using var cards = new CardSession(kit);
            if (isTestLocation)
            {
                var location = AssetDatabase.LoadAssetAtPath<LocationModel>(LocationPath);
                Assert.IsNotNull(location, LocationPath);
                cards.Slots.DestroyExpedition();
                cards.Slots.CreateExpedition(location);
            }

            var field = cards.Slots.Expedition.Field;
            var center = field.Cells.FirstOrDefault(cell => IsSurrounded(field, cell, config.CellSize));
            if (center == null)
                Assert.Ignore($"no cell has all the neighbours within {Radius} cells");

            foreach (var cell in field.Cells.Where(cell => cell != center))
                cards.Place(kit.Herb, cell, faceUp: false);

            bool isHero = path.StartsWith("Heroes/", StringComparison.Ordinal);
            var hero = cards.PlaceHero(isHero ? model : kit.Hero, center.GraphSlot.Id);
            var card = isHero ? hero : cards.Slots.Create(model, cards.Slots.Expedition.Hand);
            var points = getCells(cards, card)
                .Select(cell => Vector2Int.RoundToInt(GetOffset(cell, center, config.CellSize)))
                .Where(point => GetExtent(point) <= Radius)
                .ToHashSet();
            Assert.IsNotEmpty(points);
            return Dump(points);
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
    }
}
