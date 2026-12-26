using TheGrowth.Architecture.IOC;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.SceneObjects;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Отмена (Esc, B) выводит из области сцены: то же, что клик по её выходу (<see cref="CameraArea.Exit"/>). Выхода нет или
    /// клик не принят - отмена не использована. Подключается после отмены карт: сначала - взятая карта и инвентарь.
    /// </summary>
    public sealed class AreaExit : SharedObject, ISceneCancel
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private SceneCancel m_SceneCancel;

        [Inject]
        private LocationAreas m_Areas;

        [Inject]
        private SceneObjectInteraction m_Objects;
#pragma warning restore CS0649

        public override void Init()
        {
            m_SceneCancel.Attach(this);
        }

        public override void Dispose()
        {
            // Инжект области не удался: Dispose вызывается без Init
            m_SceneCancel?.Detach(this);
        }

        public bool TryCancel()
        {
            var exit = m_Areas.Current.Exit;
            return exit != null && m_Objects.Click(exit);
        }
    }
}
