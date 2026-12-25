using System;

namespace TheGrowth.Model.Entities
{
    /// <summary>
    /// Сущность с анимированной моделью глазами модели игры: какие анимации есть и какая крутится в покое. Компонент вида
    /// реализует его в Presentation; само проигрывание - вьюха (<see cref="Cards.ICardAnimator"/>).
    /// </summary>
    public interface ISpineAnimated
    {
        // Анимация покоя, заданная в игре; null - начальная из префаба
        string Idle { get; }

        event Action<ISpineAnimated> IdleChanged;

        // Работает и у непоказанной сущности
        bool HasAnimation(string name);

        void SetIdle(string name);
    }
}
