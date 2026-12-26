using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Core.Saves;
using TheGrowth.Model.Expeditions;
using TheGrowth.Model.GameScripts;
using TheGrowth.Model.Locations;

namespace TheGrowth.Game.Flow
{
    /// <summary>
    /// Новая игра: создать сессию из пустого сейва (тот же путь, что загрузка) -> игровое событие <c>OnGameStarted</c> (стартовые
    /// карты и открытые локации - <c>Game.script</c>) -> войти в стартовую локацию (<see cref="GameConfig.StartLocation"/> или
    /// <see cref="LocationId"/>). Старт сюжета (<c>StorySystem.Start(startStep)</c>) - когда появится StorySystem.
    /// Из Boot - запуск из сцены локации в редакторе (вместо главного меню). Локация - экспедиция (Play из сцены экспедиции):
    /// герой и карты руки пресета локации (<see cref="DebugExpeditionSetup"/>), после входа экспедиция начинается тем же путём,
    /// что <see cref="StartExpeditionRequest"/> (без хаба); пресетов нет или экспедицию нельзя начать - предупреждение и вход в
    /// локацию без экспедиции; <c>OnGameStarted</c> не вызывается - карты только из пресета. <c>OnHubEntered</c> не вызывается.
    /// </summary>
    public sealed class NewGameRequest : IFlowRequest
    {
        /// <param name="locationId">Локация вместо стартовой из конфига; null - стартовая.</param>
        /// <param name="presetId">Пресет локации экспедиции; null или такого нет - первый.</param>
        public NewGameRequest(string locationId = null, string presetId = null)
        {
            LocationId = locationId;
            PresetId = presetId;
        }

        /// <summary>
        /// Локация вместо стартовой (Play из сцены локации). Точка расширения T058: пресет (<c>StoryStep</c>),
        /// настраивающий сессию под эту локацию, - рядом, применяется между созданием сессии и входом в локацию.
        /// </summary>
        public string LocationId { get; }

        public string PresetId { get; }

        public bool IsAllowedIn(FlowState state)
        {
            return state is FlowState.Boot or FlowState.MainMenu;
        }

        public async UniTask ExecuteAsync(GameFlow flow, CancellationToken token)
        {
            var location = string.IsNullOrEmpty(LocationId) ? flow.Config.StartLocation : flow.GetLocation(LocationId);
            if (location == null)
                throw new InvalidOperationException($"{flow.Config} has no start location");

            flow.SetState(FlowState.Loading);
            var session = flow.CreateSession(new SaveGame());
            bool expedition = location.Type == LocationType.Expedition
                && new DebugExpeditionSetup(session).TryApply(location, location.FindPreset(PresetId));
            if (location.Type != LocationType.Expedition)
            {
                await session.Get<GameEventSystem>().Invoke(GameEvents.OnGameStarted);

                // Приложение закрыто во время скрипта: сессия уничтожена, дальше не идти
                token.ThrowIfCancellationRequested();
            }

            await flow.LoadLocationAsync(location, token);
            if (!expedition)
                return;

            flow.RevealLocation();
            await session.Get<LoadoutSystem>().StartExpedition(location);
        }

        public override string ToString()
        {
            return string.IsNullOrEmpty(LocationId)
                ? nameof(NewGameRequest)
                : $"{nameof(NewGameRequest)}({LocationId})";
        }
    }
}
