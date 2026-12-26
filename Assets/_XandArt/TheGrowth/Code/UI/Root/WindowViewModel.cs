using TheGrowth.Architecture.MVVM;

namespace TheGrowth.UI.Root
{
    /// <summary>
    /// VM окна слоя: окно существует, пока существует VM (открыть - положить в свойство корневой VM, закрыть -
    /// <see cref="Close"/>). Модальное окно блокирует игровой ввод, пока открыто (<see cref="UIManager"/>).
    /// </summary>
    public abstract class WindowViewModel : ViewModel
    {
        // Блокирует игровой ввод (InputService.Block), пока окно открыто
        public virtual bool IsModal
            => true;

        /// <summary>
        /// Отмена (Esc, B), когда окно верхнее. По умолчанию закрывает окно. false - окно отмену не принимает
        /// (главное меню, экран загрузки).
        /// </summary>
        public virtual bool Cancel()
        {
            Close();
            return true;
        }

        // Start и кнопка меню, когда окно верхнее. По умолчанию - как отмена; false - открыть паузу
        public virtual bool CancelByPause()
        {
            return Cancel();
        }

        public void Close()
        {
            Dispose();
        }
    }
}
