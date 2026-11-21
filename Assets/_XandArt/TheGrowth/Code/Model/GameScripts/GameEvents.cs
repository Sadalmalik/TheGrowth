using System;
using System.Collections.Generic;

namespace TheGrowth.Model.GameScripts
{
    /// <summary>
    /// Игровые события в скриптах: секции общего файла <see cref="ScriptId"/> (<c>Content/Scripts/Game.script</c>), позже — и
    /// скрипта шага сюжета (E09). Вызывает <see cref="GameEventSystem"/>. Неизвестная секция в <c>Game.script</c> — ошибка
    /// валидатора контента. Подробности события — эвалуаторами контекста (<c>expedition won</c>).
    /// </summary>
    public static class GameEvents
    {
        /// <summary>ID общего файла игровых событий (<c>Game.script</c>).</summary>
        public const string ScriptId = "Game";

        /// <summary>Экспедиция началась: после раскладки (<c>OnPlacedFirstTime</c> карт).</summary>
        public const string OnExpeditionStarted = "OnExpeditionStarted";

        /// <summary>Экспедиция закончилась: после итогов; <c>expedition won</c> — победа.</summary>
        public const string OnExpeditionEnded = "OnExpeditionEnded";

        /// <summary>Вход в хаб сменой локации (не новая игра и не загрузка).</summary>
        public const string OnHubEntered = "OnHubEntered";

        /// <summary>Пропуск хода: внутри действия пропуска, до хода монстров; тратит ли он ход (<c>add -1 to turns left</c>), решает скрипт.</summary>
        public const string OnTurnSkipped = "OnTurnSkipped";

        public static readonly IReadOnlyList<string> All = new[] { OnExpeditionStarted, OnExpeditionEnded, OnHubEntered, OnTurnSkipped };

        public static bool IsKnown(string name)
        {
            foreach (var known in All)
            {
                if (string.Equals(known, name, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }
}
