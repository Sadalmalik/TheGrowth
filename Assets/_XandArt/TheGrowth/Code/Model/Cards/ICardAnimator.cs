using Cysharp.Threading.Tasks;
using TheGrowth.Core.Entities;

namespace TheGrowth.Model.Cards
{
    /// <summary>
    /// Анимации карт глазами модели: запускает их сцена по событиям модели, модель только ждёт; анимацию модели Spine
    /// запускает скрипт. Подключает реализацию <see cref="CardAnimationSystem.Attach"/>.
    /// </summary>
    public interface ICardAnimator
    {
        // Анимаций сущности нет или она не показана - завершено сразу. Сущность может быть уже уничтожена
        UniTask Wait(Entity entity);

        // Проиграть анимацию модели один раз; false - прервана, true - доиграла или сущность не показана
        UniTask<bool> PlaySpine(Entity entity, string animation);

        // Пауза между картами раздачи; карта не показана - без паузы
        UniTask WaitDealInterval(Entity card);
    }
}
