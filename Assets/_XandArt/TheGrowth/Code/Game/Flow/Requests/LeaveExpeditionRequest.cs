using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Model.Expeditions;
using UnityEngine;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Выход из закончившейся экспедиции (кнопка экрана итогов, E06): только когда экспедиция не идёт
    /// (<c>ExpeditionSystem.IsActive == false</c>), иначе отказ с предупреждением. Смена локации
    /// (<see cref="GameFlow.ChangeLocationAsync"/>: <c>OnExpeditionEnded</c>, выгрузка, вход, <c>OnHubEntered</c>) на хаб
    /// возврата (<see cref="GameFlow.GetReturnHub"/>: последний хаб сессии, его нет - стартовая локация).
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

            await flow.ChangeLocationAsync(flow.GetReturnHub(), token);
        }

        public override string ToString()
        {
            return nameof(LeaveExpeditionRequest);
        }
    }
}
