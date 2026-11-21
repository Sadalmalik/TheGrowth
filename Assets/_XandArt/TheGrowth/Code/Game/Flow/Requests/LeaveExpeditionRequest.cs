using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.Locations;
using UnityEngine;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Выход из закончившейся экспедиции (кнопка экрана итогов, E06): только когда экспедиция не идёт
    /// (<c>ExpeditionSystem.IsActive == false</c>), иначе отказ с предупреждением. Порядок: выгрузить экспедицию -> войти в хаб
    /// возврата (<see cref="GameFlow.GetReturnHub"/>: последний хаб сессии, его нет - стартовая локация) ->
    /// <c>OnHubEntered</c>.
    /// </summary>
    public sealed class LeaveExpeditionRequest : IFlowRequest
    {
        public bool IsAllowedIn(FlowState state)
        {
            return state == FlowState.Expedition;
        }

        public async UniTask ExecuteAsync(GameFlow flow, CancellationToken token)
        {
            var expedition = flow.Session.Get<ExpeditionSystem>();
            if (expedition.IsActive)
            {
                Debug.LogWarning($"[Flow] {this} refused: the expedition in {expedition.Location} is not over");
                return;
            }

            var hub = flow.GetReturnHub();
            flow.SetState(FlowState.Loading);
            await flow.UnloadLocationAsync();
            await flow.LoadLocationAsync(hub, token);
            if (hub.Type == LocationType.Hub)
                await flow.InvokeHubEnteredAsync();
        }

        public override string ToString()
        {
            return nameof(LeaveExpeditionRequest);
        }
    }
}
