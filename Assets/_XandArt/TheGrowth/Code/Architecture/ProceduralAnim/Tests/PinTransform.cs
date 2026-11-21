using UnityEngine;
using UnityEngine.Serialization;

namespace TheGrowth.Architecture.ProceduralAnim
{
    /// <summary>
    /// Помощник демо-сцены процедурных анимаций (<c>ProcAnimTest.unity</c>): держит объект на месте в редакторе — в нуле или
    /// в последней позиции. Перенесён из кода прототипа при его удалении (E04), чтобы сцена не потеряла компонент.
    /// </summary>
    [ExecuteInEditMode]
    public sealed class PinTransform : MonoBehaviour
    {
        [SerializeField]
        [FormerlySerializedAs("_mode")]
        private Mode m_Mode;

        private Vector3 m_Position;

        private void OnDrawGizmosSelected()
        {
            switch (m_Mode)
            {
                case Mode.None:
                    m_Position = transform.position;
                    return;
                case Mode.Zero:
                    transform.position = Vector3.zero;
                    m_Position = Vector3.zero;
                    return;
                case Mode.Position:
                    transform.position = m_Position;
                    return;
            }
        }

        /// <summary>Номера явные: режим хранится числом в сцене.</summary>
        public enum Mode
        {
            None = 0,
            Zero = 1,
            Position = 2,
        }
    }
}
