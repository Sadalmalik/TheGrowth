using System;
using TheGrowth.UI.Root;

namespace TheGrowth.UI.Hub
{
    /// <summary>
    /// Интерфейс хаба: кнопка меню. Не модальный: сцена под ним доступна, отмена открывает паузу.
    /// </summary>
    public sealed class HubViewModel : WindowViewModel
    {
        private readonly UIManager m_UI;

        public override bool IsModal => false;

        public HubViewModel(UIManager ui)
        {
            m_UI = ui ?? throw new ArgumentNullException(nameof(ui));
        }

        // Тот же ввод, что Start
        public void OpenMenu()
        {
            if (!IsDisposed)
                m_UI.HandleInput(cancel: false, pause: true);
        }

        public override bool Cancel()
        {
            return false;
        }
    }
}
