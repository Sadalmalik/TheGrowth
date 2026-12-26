using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Content;
using TheGrowth.Model.Decks;
using TheGrowth.Model.Locations;

namespace TheGrowth.EditorTools.Decks
{
    /// <summary>
    /// Итоги колоды для инспектора: сколько карт раскладывается и остается, что выйдет на локации. Считается без
    /// <c>SpawnSlot</c>: нехватку подходящих клеток показывает проверка контента (<see cref="DeckChecks.CheckSpawnSlots"/>).
    /// </summary>
    public static class DeckSummaryTool
    {
        /// <summary>
        /// Карты строк с галочкой "не раскладывать" или без нее. Строки, которые раскладка пропускает
        /// (<see cref="DeckEntry.IsValid"/>), не считаются.
        /// </summary>
        /// <param name="model">Только этого конфига; null - всех.</param>
        public static long CountCards(DeckModel deck, bool keepInDeck, EntityModel model = null)
        {
            return deck.Entries
                .Where(entry => entry is { IsValid: true } && entry.KeepInDeck == keepInDeck)
                .Where(entry => model == null || entry.Model == model)
                .Sum(entry => (long)entry.Count);
        }

        // Сколько карт конфига в колоде: "12", с остающимися в колоде - "12 + 4"; null - нет
        public static string DescribeCount(DeckModel deck, EntityModel model)
        {
            var onField = CountCards(deck, keepInDeck: false, model);
            var inDeck = CountCards(deck, keepInDeck: true, model);
            if (inDeck > 0)
                return $"{onField} + {inDeck}";

            return onField > 0 ? onField.ToString() : null;
        }

        // Колода у локации должна быть задана
        public static DeckLocationInfo Describe(LocationModel location)
        {
            var graph = location.Graph;
            if (graph == null)
                return CreateError(
                    location,
                    DeckLocationState.NoGraph,
                    "Graph is not set",
                    "The location config has no field graph: there is nowhere to deal the cards");

            var slots = graph.Slots.Where(slot => slot != null).ToList();
            var spawnCount = slots.Count(slot => slot.HasTag(DealSystem.PlayerSpawnTag));
            if (spawnCount == 0)
                return CreateError(
                    location,
                    DeckLocationState.NoPlayerSpawn,
                    $"no {DealSystem.PlayerSpawnTag} cell",
                    $"No cell of the field graph is tagged {DealSystem.PlayerSpawnTag}: the hero can't be dealt");

            var deck = location.Deck;
            var cellCount = slots.Count - spawnCount;
            var cardCount = CountCards(deck, keepInDeck: false);
            var state = GetState(cellCount, cardCount, deck.FillerCard != null);
            var result = state switch
            {
                DeckLocationState.Filled => $"{cellCount - cardCount} filled with {ContentCatalogTool.GetName(deck.FillerCard)}",
                DeckLocationState.EmptyCells => $"{cellCount - cardCount} empty",
                DeckLocationState.CardsLeft when cardCount - cellCount == 1 => "1 card stays in deck",
                DeckLocationState.CardsLeft => $"{cardCount - cellCount} cards stay in deck",
                DeckLocationState.Full => "full",
                _ => string.Empty,
            };
            return new DeckLocationInfo(
                location,
                state,
                $"{Format(cellCount, "cell")} for cards",
                result,
                $"{Format(slots.Count, "cell")} in the graph, {spawnCount} tagged {DealSystem.PlayerSpawnTag} (for the hero). " +
                $"{Format(cardCount, "card")} to deal");
        }

        private static DeckLocationState GetState(long cellCount, long cardCount, bool hasFiller)
        {
            if (cardCount == cellCount)
                return DeckLocationState.Full;

            if (cardCount > cellCount)
                return DeckLocationState.CardsLeft;

            return hasFiller ? DeckLocationState.Filled : DeckLocationState.EmptyCells;
        }

        private static DeckLocationInfo CreateError(
            LocationModel location,
            DeckLocationState state,
            string cells,
            string details)
        {
            return new DeckLocationInfo(location, state, cells, "can't deal", details);
        }

        private static string Format(long count, string noun)
        {
            return count == 1 ? $"1 {noun}" : $"{count} {noun}s";
        }
    }
}
