using System;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.GameScripts;
using UnityEngine;

namespace TheGrowth.Model.Expeditions
{
    /// <summary>
    /// Узлы хода экспедиции (<see cref="ExpeditionSystem"/>). Вне экспедиции команды ничего не делают, эвалуаторы возвращают 0 - с
    /// предупреждением в лог; <c>end turn</c> и <c>end expedition</c> вне действия игрока - тоже.
    /// </summary>
    internal static class ExpeditionNodeUtility
    {
        public const string NoExpedition = "there is no active expedition";

        public static void Warn(Command command, string node, string reason)
        {
            Debug.LogWarning($"[Expedition] {command.Location}: {node}: {reason}, the command does nothing");
        }

        // Значение эвалуатора экспедиции; экспедиции нет - 0, предупреждение в лог
        public static int Evaluate(ScriptContext context, string node, Func<ExpeditionSystem, int> value)
        {
            var system = context.Get<ExpeditionSystem>();
            if (system.IsActive)
                return value(system);

            Debug.LogWarning($"[Expedition] {context.Execution?.Name ?? "no script"}: {node}: {NoExpedition}, 0 is used");
            return 0;
        }
    }

    /// <summary>
    /// Запросить конец хода: обрабатывается после действия игрока (<c>OnStep</c> верхних карт клеток поля, затем номер хода;
    /// счётчик ходов меняют только скрипты).
    /// Повторный в том же действии - один конец хода.
    /// </summary>
    [Script("end_turn", "end turn")]
    [ScriptInfo(
        ScriptCategory.Expedition,
        "Заканчивает ход: после действия игрока открытые верхние карты поля выполнят OnStep. Оставшиеся ходы не тратит. Вне действия игрока не работает.")]
    public sealed class EndTurnCommand : InstantCommand
    {
        protected override void Run(ScriptContext context)
        {
            if (!context.Get<ExpeditionSystem>().TryRequestEndTurn(out var reason))
                ExpeditionNodeUtility.Warn(this, "end turn", reason);
        }
    }

    /// <summary>
    /// Закончить экспедицию победой или поражением: текущий скрипт дорабатывает, остаток хода пропускается, затем итоги.
    /// Повторный в том же действии - первый итог остаётся, предупреждение.
    /// </summary>
    [Script("end_expedition", "end expedition with [Result]")]
    [ScriptInfo(
        ScriptCategory.Expedition,
        "Заканчивает экспедицию победой или поражением после текущего действия, оставшиеся OnStep не сработают. Работает и в OnStep, но не при раскладке карт.")]
    public sealed class EndExpeditionCommand : InstantCommand
    {
        public ExpeditionResult Result;

        protected override void Run(ScriptContext context)
        {
            if (!context.Get<ExpeditionSystem>().TryRequestEnd(Result, out var reason))
                ExpeditionNodeUtility.Warn(this, $"end expedition with {Result.ToString().ToLowerInvariant()}", reason);
        }
    }

    // Задать счетчик ходов экспедиции
    [Script("set_turns_left", "set turns left to [Turns]")]
    [ScriptInfo(
        ScriptCategory.Expedition,
        "Задаёт, сколько ходов осталось. Ноль сам не заканчивает экспедицию — это делает end expedition.")]
    public sealed class SetTurnsLeftCommand : InstantCommand
    {
        public Evaluator<int> Turns;

        protected override void Run(ScriptContext context)
        {
            var system = context.Get<ExpeditionSystem>();
            if (system.IsActive)
                system.SetTurnsLeft(Turns.Evaluate(context));
            else
                ExpeditionNodeUtility.Warn(this, "set turns left", ExpeditionNodeUtility.NoExpedition);
        }
    }

    // Прибавить к счетчику ходов экспедиции; вычитание - отрицательным числом. Переполнение - ошибка исполнения
    [Script("add_turns_left", "add [Amount] to turns left")]
    [ScriptInfo(
        ScriptCategory.Expedition,
        "Прибавляет к оставшимся ходам; отрицательное число отнимает. Ноль сам не заканчивает экспедицию — это делает end expedition.")]
    public sealed class AddTurnsLeftCommand : InstantCommand
    {
        public Evaluator<int> Amount;

        protected override void Run(ScriptContext context)
        {
            var system = context.Get<ExpeditionSystem>();
            if (system.IsActive)
                system.AddTurnsLeft(Amount.Evaluate(context));
            else
                ExpeditionNodeUtility.Warn(this, "add to turns left", ExpeditionNodeUtility.NoExpedition);
        }
    }

    // Счетчик ходов экспедиции; экспедиции нет - 0
    [Script("turns_left", "turns left")]
    [ScriptInfo(ScriptCategory.Expedition, "Сколько ходов осталось. Вне экспедиции — 0.")]
    public sealed class TurnsLeftEvaluator : Evaluator<int>
    {
        public override int Evaluate(ScriptContext context)
        {
            return ExpeditionNodeUtility.Evaluate(context, "turns left", system => system.TurnsLeft);
        }
    }

    // Номер текущего хода экспедиции (первый - 1); экспедиции нет - 0
    [Script("turn_number", "turn number")]
    [ScriptInfo(ScriptCategory.Expedition, "Номер текущего хода, первый — 1. Вне экспедиции — 0.")]
    public sealed class TurnNumberEvaluator : Evaluator<int>
    {
        public override int Evaluate(ScriptContext context)
        {
            return ExpeditionNodeUtility.Evaluate(context, "turn number", system => system.TurnNumber);
        }
    }

    /// <summary>
    /// Экспедиция закончилась победой: истина только в событии <c>OnExpeditionEnded</c> при победе (итог - данные события в
    /// контексте, <see cref="ExpeditionEnded"/>). Вне события - false с предупреждением.
    /// </summary>
    [Script("expedition_won", "expedition won")]
    [ScriptInfo(
        ScriptCategory.Expedition,
        "Экспедиция закончилась победой. Работает только в событии OnExpeditionEnded, в других местах — ложь.")]
    public sealed class ExpeditionWonCondition : Condition
    {
        public override bool Check(ScriptContext context)
        {
            var ended = context.GetOptional<ExpeditionEnded>();
            if (ended != null)
                return ended.Result == ExpeditionResult.Victory;

            Debug.LogWarning($"[Expedition] {context.Execution?.Name ?? "no script"}: expedition won: used outside {GameEvents.OnExpeditionEnded}, false is used");
            return false;
        }
    }
}
