using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Scripting;

namespace TheGrowth.Presentation.SceneObjects
{
    /// <summary>
    /// Действия игрока с объектами сцены, общие для мыши, касания и геймпада: какая вьюха наведена и принимаются ли клики. Как
    /// объект отвечает, решает вьюха (<see cref="SceneObjectView"/>). Пока ввод заблокирован (переход, осмотр карты, модальное
    /// окно) или идёт скрипт, влияющий на игру, в том числе прошлый клик, объекты не реагируют.
    /// </summary>
    public sealed class SceneObjectInteraction : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private ScriptRunner m_Runner;

        [Inject]
        private InputService m_Input;
#pragma warning restore CS0649

        public bool IsActive => !m_Input.IsBlocked && !m_Runner.HasGameplayRuns;

        // Вьюха под указателем или выбранная геймпадом: у одного объекта их может быть видно несколько
        public SceneObjectView Hovered { get; private set; }

        public override void Dispose()
        {
            Hovered = null;
        }

        // Каждый кадр: вьюха под указателем или null
        public void Point(SceneObjectView view)
        {
            var target = view != null && IsActive && view.IsInteractive ? view : null;
            if (Hovered != null && Hovered != target)
                Hovered.SetHovered(false);

            Hovered = target;

            // И без смены цели: скрытие вьюхи сбрасывает ее наведение
            if (Hovered != null)
                Hovered.SetHovered(true);
        }

        // Клики не принимаются - ничего
        public void Click(SceneObjectView view)
        {
            if (view != null && IsActive && view.IsInteractive)
                view.Click();
        }
    }
}
