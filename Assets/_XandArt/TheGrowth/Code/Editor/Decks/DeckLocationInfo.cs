using TheGrowth.Model.Locations;

namespace TheGrowth.EditorTools.Decks
{
    public enum DeckLocationState
    {
        NoGraph,
        NoPlayerSpawn,

        // Карт меньше, чем клеток: остальные закроет заполнитель
        Filled,

        // Карт меньше, чем клеток, заполнителя нет
        EmptyCells,

        // Карт столько же, сколько клеток
        Full,

        // Карт больше, чем клеток
        CardsLeft,
    }

    // Что выйдет при раскладке колоды на локации (DeckSummaryTool.Describe)
    public sealed class DeckLocationInfo
    {
        public LocationModel Location { get; }

        public DeckLocationState State { get; }

        // Клетки под карты или почему их нет
        public string Cells { get; }

        public string Result { get; }

        // Расчет - для подсказки
        public string Details { get; }

        public DeckLocationInfo(
            LocationModel location,
            DeckLocationState state,
            string cells,
            string result,
            string details)
        {
            Location = location;
            State = state;
            Cells = cells;
            Result = result;
            Details = details;
        }
    }
}
