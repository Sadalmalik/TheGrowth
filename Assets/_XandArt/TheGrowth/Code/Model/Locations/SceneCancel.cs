using System;
using TheGrowth.Architecture.IOC;

namespace TheGrowth.Model.Locations
{
    /// <summary>
    /// Отмена (Esc, B) в сцене локации (система сессии): окно UI сначала предлагает её сцене, потом открывает паузу. Сцена и UI
    /// друг на друга не ссылаются. Без сцены отменять нечего.
    /// </summary>
    public sealed class SceneCancel : SharedObject
    {
        private ISceneCancel m_Scene;

        public void Attach(ISceneCancel scene)
        {
            if (m_Scene != null)
                throw new InvalidOperationException("Another scene is attached");

            m_Scene = scene ?? throw new ArgumentNullException(nameof(scene));
        }

        public void Detach(ISceneCancel scene)
        {
            if (m_Scene == scene)
                m_Scene = null;
        }

        public bool TryCancel()
        {
            return m_Scene != null && m_Scene.TryCancel();
        }
    }
}
