using TheGrowth.Architecture.Input;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Scripting;
using TheGrowth.Presentation.Locations;

namespace TheGrowth.Presentation.SceneObjects
{
    /// <summary>
    /// Действия игрока с объектами сцены (<see cref="IPointerObject"/>), общие для мыши, касания и геймпада: какой объект
    /// наведён и принимаются ли клики. Как объект отвечает, решает он сам. Пока ввод заблокирован (переход, осмотр карты,
    /// модальное окно) или идёт скрипт, влияющий на игру, в том числе прошлый клик, объекты не реагируют.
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

        // Под указателем или выбран геймпадом. У одной сущности может быть видно несколько вьюх, здесь - одна из них
        public IPointerObject Hovered { get; private set; }

        public override void Dispose()
        {
            Hovered = null;
        }

        // Каждый кадр: объект под указателем или null
        public void Point(IPointerObject target)
        {
            var hovered = CanClick(target) ? target : null;
            if (Hovered != hovered)
                Hovered?.SetHovered(false);

            Hovered = hovered;

            // И без смены цели: скрытие объекта сбрасывает его наведение
            Hovered?.SetHovered(true);
        }

        // Клики не принимаются - false
        public bool Click(IPointerObject target)
        {
            if (!CanClick(target))
                return false;

            target.Click();
            return true;
        }

        private bool CanClick(IPointerObject target)
        {
            return target != null && IsActive && target.IsInteractive;
        }
    }
}
