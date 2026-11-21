using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.Cards
{
    // Карта, чей хук выполняется или чье свойство вычисляется: [active card]
    public sealed class ActiveCard : IContextData
    {
        public ActiveCard(Entity card)
        {
            Card = card;
        }

        public Entity Card { get; }
    }

    // В OnCovered - карта, которая легла сверху; в OnUnCovered - карта, которая ушла: [covering card]
    public sealed class CoveringCard : IContextData
    {
        public CoveringCard(Entity card)
        {
            Card = card;
        }

        public Entity Card { get; }
    }

    // Текущая карта цикла for each card in [...]: [iterating card]
    public sealed class IteratingCard : IContextData
    {
        public IteratingCard(Entity card)
        {
            Card = card;
        }

        public Entity Card { get; }
    }

    // Глубина вложенных реакций карт в запуске (первый хук - 1): защита стека от зацикливания реакций
    public sealed class ReactionDepth : IContextData
    {
        public ReactionDepth(int depth)
        {
            Depth = depth;
        }

        public int Depth { get; }
    }
}
