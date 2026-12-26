using System;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.SceneObjects;

namespace TheGrowth.Presentation.Locations
{
    // Что выбрал игрок в сцене: карта, вьюха объекта сцены или ничего
    public readonly struct PointerTarget : IEquatable<PointerTarget>
    {
        public Entity Card { get; }

        public SceneObjectView Object { get; }

        public PointerTarget(Entity card)
        {
            Card = card;
            Object = null;
        }

        public PointerTarget(SceneObjectView view)
        {
            Card = null;
            Object = view;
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
