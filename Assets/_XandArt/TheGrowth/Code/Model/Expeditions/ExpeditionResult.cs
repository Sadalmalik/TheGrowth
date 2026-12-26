using TheGrowth.Core.Scripting;
using TheGrowth.Model.Locations;

namespace TheGrowth.Model.Expeditions
{
    // Итог экспедиции: end expedition with victory / end expedition with defeat
    public enum ExpeditionResult
    {
        [ScriptToken("victory")]
        Victory,

        [ScriptToken("defeat")]
        Defeat,
    }

    /// <summary>
    /// Экспедиция закончилась (<see cref="ExpeditionSystem.Ended"/> и <c>EventBus</c>): итоги уже подведены - герой, способности и
    /// (при победе) рюкзак в инвентаре, слоты экспедиции уничтожены. Для сюжета и UI. Ждёт игрока на экране итогов
    /// (<see cref="ExpeditionSystem.PendingEnd"/>), затем в контексте скриптов события <c>OnExpeditionEnded</c> - данные для
    /// условия <c>expedition won</c>.
    /// </summary>
    public sealed class ExpeditionEnded : IContextData
    {
        public ExpeditionEnded(LocationModel location, ExpeditionResult result)
        {
            Location = location;
            Result = result;
        }

        public LocationModel Location { get; }

        public ExpeditionResult Result { get; }

        public override string ToString()
        {
            return $"expedition {Location?.Id ?? "null"} ended: {Result}";
        }
    }
}
