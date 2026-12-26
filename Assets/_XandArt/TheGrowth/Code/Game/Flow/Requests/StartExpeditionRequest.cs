using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Model.Expeditions;
using UnityEngine;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Старт экспедиции из хаба по выбору для экспедиции (<c>LoadoutSystem</c>). Проверки до любых изменений
    /// (<c>LoadoutSystem.CanStartExpedition</c>): локация - экспедиция с полем, экспедиция не идёт, герой выбран (T017), карты
    /// выбора - в инвентаре; нарушение - отказ с предупреждением, состояние не меняется. Порядок:
    /// выгрузить хаб (он уже запомнен как последний - <c>LocationSystem.LastHub</c>, при входе в него) -> загрузить сцену
    /// экспедиции -> область локации -> раскладка (<c>ExpeditionSystem.Start</c>: герой и способности перемещаются из инвентаря)
    /// -> <c>OnExpeditionStarted</c>. Отправляет команда <c>start expedition</c>.
    /// </summary>
    public sealed class StartExpeditionRequest : IFlowRequest
    {
        public StartExpeditionRequest(string locationId)
        {
            LocationId = locationId;
        }

        public string LocationId { get; }

        public bool IsAllowedIn(FlowState state)
        {
            return state == FlowState.Hub;
        }

        public async UniTask ExecuteAsync(GameFlow flow, CancellationToken token)
        {
            var location = flow.GetLocation(LocationId);
            var loadout = flow.Session.Get<LoadoutSystem>();
            if (!loadout.CanStartExpedition(location, out var reason))
            {
                Debug.LogWarning($"[Flow] {this} refused: {reason}");
                return;
            }

            flow.SetState(FlowState.Loading);
            await flow.UnloadLocationAsync();
            await flow.LoadLocationAsync(location, token);
            flow.RevealLocation();
            await loadout.StartExpedition(location);
        }

        public override string ToString()
        {
            return $"{nameof(StartExpeditionRequest)}({LocationId})";
        }
    }
}
