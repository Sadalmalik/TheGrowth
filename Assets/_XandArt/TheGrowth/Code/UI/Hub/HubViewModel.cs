using System;
using TheGrowth.Model.Locations;
using TheGrowth.UI.Root;

namespace TheGrowth.UI.Hub
{
    /// <summary>
    /// Интерфейс хаба: кнопка меню. Не модальный: сцена под ним доступна. Отмена - сначала для сцены (вернуть взятую карту,
    /// свернуть инвентарь), нечего отменять - пауза; Start и кнопка меню открывают паузу сразу.
    /// </summary>
    public sealed class HubViewModel : WindowViewModel
    {
        private readonly UIManager m_UI;
        private readonly SceneCancel m_Scene;

        public override bool IsModal => false;

        public HubViewModel(UIManager ui, SceneCancel scene)
        {
            m_UI = ui ?? throw new ArgumentNullException(nameof(ui));
            m_Scene = scene ?? throw new ArgumentNullException(nameof(scene));
        }

        // Тот же ввод, что Start
        public void OpenMenu()
        {
            if (!IsDisposed)
                m_UI.HandleInput(cancel: false, pause: true);
        }

        public override bool Cancel()
        {
            return m_Scene.TryCancel();
        }

        public override bool CancelByPause()
        {
            return false;
        }
    }
}
