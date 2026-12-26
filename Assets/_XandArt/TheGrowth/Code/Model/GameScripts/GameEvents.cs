using System;
using System.Collections.Generic;
using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.GameScripts
{
    /// <summary>
    /// Игровые события в скриптах: секции общего файла <see cref="ScriptId"/> (<c>Content/Scripts/Game.script</c>), скриптов
    /// объектов сцены, позже - и скрипта шага сюжета (E09). Вызывает <see cref="GameEventSystem"/>. Неизвестная секция в
    /// <c>Game.script</c> - ошибка валидатора контента. Подробности события - эвалуаторами контекста (<c>expedition won</c>).
    /// </summary>
    public static class GameEvents
    {
        // ID общего файла игровых событий (Game.script)
        public const string ScriptId = "Game";

        // Новая игра: сессия создана, стартовая локация еще не загружена (не загрузка сейва и не Play из сцены экспедиции)
        public const string OnGameStarted = "OnGameStarted";

        // Экспедиция началась: после раскладки (OnPlacedFirstTime карт)
        public const string OnExpeditionStarted = "OnExpeditionStarted";

        // Экспедиция закончилась: после экрана итогов, до возврата в хаб; expedition won - победа
        public const string OnExpeditionEnded = "OnExpeditionEnded";

        // Вход в хаб сменой локации (не новая игра и не загрузка)
        public const string OnHubEntered = "OnHubEntered";

        /// <summary>Пропуск хода: внутри действия пропуска, до хода монстров; тратит ли он ход (<c>add -1 to turns left</c>), решает скрипт.</summary>
        public const string OnTurnSkipped = "OnTurnSkipped";

        public static readonly IReadOnlyList<ScriptSectionDeclaration> All = new[]
        {
            new ScriptSectionDeclaration(
                OnGameStarted,
                "Новая игра, до входа в первую локацию: стартовые карты и открытые локации. При загрузке не срабатывает."),
            new ScriptSectionDeclaration(
                OnExpeditionStarted,
                "Экспедиция началась: карты разложены, их OnPlacedFirstTime уже сработали."),
            new ScriptSectionDeclaration(
                OnExpeditionEnded,
                "Игрок закрыл экран итогов. Поля, hero и переменных экспедиции уже нет, вернувшиеся карты — в инвентаре. Победа или поражение — условие expedition won."),
            new ScriptSectionDeclaration(
                OnHubEntered,
                "Игрок вошёл в хаб из другой локации. При новой игре и загрузке не срабатывает."),
            new ScriptSectionDeclaration(
                OnTurnSkipped,
                "Игрок пропустил ход; OnStep карт — после этого события. Пропуск сам не тратит оставшиеся ходы — это делает скрипт."),
        };

        public static bool IsKnown(string name)
        {
            foreach (var known in All)
            {
                if (string.Equals(known.Name, name, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }
}
