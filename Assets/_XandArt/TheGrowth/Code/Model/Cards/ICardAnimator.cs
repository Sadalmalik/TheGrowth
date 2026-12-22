using Cysharp.Threading.Tasks;
using TheGrowth.Core.Entities;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Анимации карт глазами модели: запускает их сцена по событиям модели, модель только ждёт. Подключает реализацию
    /// <see cref="CardAnimationSystem.Attach"/>.
    /// </summary>
    public interface ICardAnimator
    {
        // Анимаций сущности нет или она не показана - завершено сразу. Сущность может быть уже уничтожена
        UniTask Wait(Entity entity);

        // Пауза между картами раздачи; карта не показана - без паузы
        UniTask WaitDealInterval(Entity card);
    }
}
