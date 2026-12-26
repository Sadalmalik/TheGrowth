using System;
using TheGrowth.Core.Entities;

namespace TheGrowth.Presentation.Locations
{
    // Что выбрал игрок в сцене: карта, объект или ничего
    public readonly struct PointerTarget : IEquatable<PointerTarget>
    {
        public Entity Card { get; }

        public IPointerObject Object { get; }

        public PointerTarget(Entity card)
        {
            Card = card;
            Object = null;
        }

        public PointerTarget(IPointerObject target)
        {
            Card = null;
            Object = target;
        }

        public bool Equals(PointerTarget other)
        {
            return Card == other.Card && Object == other.Object;
        }

        public override bool Equals(object other)
        {
            return other is PointerTarget target && Equals(target);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Card, Object);
        }
    }
}
