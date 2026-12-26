using System;
using System.Collections.Generic;
using TheGrowth.Architecture.IOC;

namespace TheGrowth.Model.Locations
{
    /// <summary>
    /// Отмена (Esc, B) в сцене локации (система сессии): окно UI сначала предлагает её сцене, потом открывает паузу. Сцена и UI
    /// друг на друга не ссылаются. Обработчиков может быть несколько, отменяет первый по порядку подключения, которому есть
    /// что отменить. Без сцены отменять нечего.
    /// </summary>
    public sealed class SceneCancel : SharedObject
    {
        private readonly List<ISceneCancel> m_Handlers = new List<ISceneCancel>();

        public void Attach(ISceneCancel handler)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            if (m_Handlers.Contains(handler))
                throw new InvalidOperationException($"{handler} is already attached");

            m_Handlers.Add(handler);
        }

        public void Detach(ISceneCancel handler)
        {
            m_Handlers.Remove(handler);
        }

        public bool TryCancel()
        {
            foreach (var handler in m_Handlers)
            {
                if (handler.TryCancel())
                    return true;
            }

            return false;
        }
    }
}
