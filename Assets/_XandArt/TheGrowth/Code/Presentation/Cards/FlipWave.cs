using UnityEngine;

namespace TheGrowth.Presentation.Cards
{
    /// <summary>
    /// Очередь переворотов, начатых в одном кадре; одна на все вьюхи карт локации. Новый кадр - новая очередь.
    /// </summary>
    internal sealed class FlipWave
    {
        private int m_Frame = -1;
        private int m_Count;

        // Номер переворота в текущем кадре, с 0
        public int TakeTurn()
        {
            var frame = Time.frameCount;
            if (m_Frame != frame)
            {
                m_Frame = frame;
                m_Count = 0;
            }

            return m_Count++;
        }
    }
}
