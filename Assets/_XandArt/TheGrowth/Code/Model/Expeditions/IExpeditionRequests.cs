using TheGrowth.Architecture.IOC;

namespace TheGrowth.Model.Expeditions
{
    /// <summary>
    /// Запрос старта экспедиции из нижних слоёв (команда <c>start expedition</c>): реализует Game (<c>GameFlow</c>, глобальная
    /// область) - герой и способности берутся из выбора (<see cref="LoadoutSystem"/>). Переход может начаться сразу, до возврата из
    /// вызова: локация выгружается, её скрипты отменяются.
    /// </summary>
    public interface IExpeditionRequests : ISharedInterface
    {
        void RequestStart(string locationId);
    }
}
