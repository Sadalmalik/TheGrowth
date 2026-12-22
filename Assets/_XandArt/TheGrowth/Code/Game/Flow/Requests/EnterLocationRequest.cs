using System.Threading;
using Cysharp.Threading.Tasks;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Смена локации в сессии: выгрузить текущую -> загрузить новую (<see cref="GameFlow.ChangeLocationAsync"/>). Вход в хаб -
    /// игровое событие <c>OnHubEntered</c> (автосейв входа в хаб - скриптом: <c>OnHubEntered: autosave</c> в <c>Game.script</c>);
    /// новая игра и загрузка в хаб входят без этого запроса и событие не вызывают. Экспедиция начинается только
    /// <see cref="StartExpeditionRequest"/>: вход сюда в локацию экспедиции экспедицию не начинает.
    /// </summary>
    public sealed class EnterLocationRequest : IFlowRequest
    {
        public EnterLocationRequest(string locationId)
        {
            LocationId = locationId;
        }

        public string LocationId { get; }

        public bool IsAllowedIn(FlowState state)
        {
            return state is FlowState.Hub or FlowState.Expedition;
        }

        public async UniTask ExecuteAsync(GameFlow flow, CancellationToken token)
        {
            await flow.ChangeLocationAsync(flow.GetLocation(LocationId), token);
        }

        public override string ToString()
        {
            return $"{nameof(EnterLocationRequest)}({LocationId})";
        }
    }
}
