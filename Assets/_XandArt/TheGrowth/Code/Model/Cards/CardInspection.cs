using System;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Entities;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Осматриваемая карта (система сессии, не сохраняется): связь сцены, которая показывает карту крупно, и UI с её
    /// текстами - они друг на друга не ссылаются. Начинает осмотр сцена, закончить может любая сторона.
    /// </summary>
    public sealed class CardInspection : SharedObject
    {
        // Осмотра нет - null
        public Entity Card { get; private set; }

        public event Action Changed;

        public void Open(Entity card)
        {
            if (Card != null)
                throw new InvalidOperationException($"{Card} is already inspected");

            Card = card ?? throw new ArgumentNullException(nameof(card));
            Changed?.Invoke();
        }

        public void Close()
        {
            if (Card == null)
                return;

            Card = null;
            Changed?.Invoke();
        }
    }
}
