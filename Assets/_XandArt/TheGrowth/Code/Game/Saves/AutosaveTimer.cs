using System;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Saves;
using TheGrowth.Game.Flow;
using UnityEngine;

namespace TheGrowth.Game.Saves
{
    /// <summary>
    /// Таймер автосейва (глобальная область). Время копится только в состояниях Hub и Expedition вне паузы
    /// (<see cref="GameFlow.IsPaused"/>). По истечении <see cref="Interval"/> — один запрос автосейва
    /// (<see cref="SaveGameRequest.Autosave"/>), который ждёт точки сохранения; пока он не исполнен, новых нет. Любое успешное
    /// сохранение (<see cref="GameFlow.Saved"/>, ручное тоже) обнуляет время; запрос таймера, завершившийся без записи (ошибка,
    /// сессия закончилась раньше точки сохранения), — тоже: следующая попытка — через интервал. Новая сессия (новая игра,
    /// загрузка — <see cref="GameFlow.SessionCreated"/>) тоже обнуляет время. Интервал 0 — таймер выключен.
    /// Время — по часам из конструктора (в тестах — подменные); <see cref="Tick"/> вызывает <c>GameStarter</c> каждый кадр.
    /// </summary>
    public sealed class AutosaveTimer : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private GameFlow m_Flow;
#pragma warning restore CS0649

        private readonly Func<double> m_Clock;
        private double m_LastTime;

        /// <param name="interval">Интервал, секунды (<see cref="GameConfig.AutosaveInterval"/>); 0 и меньше — таймер выключен.</param>
        /// <param name="clock">Время в секундах; по умолчанию <c>Time.realtimeSinceStartupAsDouble</c>.</param>
        public AutosaveTimer(double interval, Func<double> clock = null)
        {
            Interval = Math.Max(0d, interval);
            m_Clock = clock ?? (() => Time.realtimeSinceStartupAsDouble);
        }

        public double Interval { get; }

        /// <summary>Накопленное время с последнего сохранения, секунды.</summary>
        public double Elapsed { get; private set; }

        /// <summary>Запрос автосейва таймера отправлен и ещё не исполнен.</summary>
        public bool IsPending { get; private set; }

        /// <summary>Время сейчас копится: состояние Hub или Expedition, не пауза.</summary>
        public bool IsCounting => (m_Flow.State is FlowState.Hub or FlowState.Expedition) && !m_Flow.IsPaused;

        public override void Init()
        {
            m_LastTime = m_Clock();
            m_Flow.Saved += HandleSaved;
            m_Flow.SessionCreated += Reset;
        }

        /// <summary>Недособранная глобальная область (ошибка инжекта) тоже уничтожается: <c>GameFlow</c> может не быть.</summary>
        public override void Dispose()
        {
            if (m_Flow == null)
                return;

            m_Flow.Saved -= HandleSaved;
            m_Flow.SessionCreated -= Reset;
        }

        /// <summary>Прошедшее с прошлого вызова время — в накопленное (если считает), по истечении интервала — запрос автосейва.</summary>
        public void Tick()
        {
            var now = m_Clock();
            var delta = Math.Max(0d, now - m_LastTime);
            m_LastTime = now;
            if (Interval <= 0d || !IsCounting)
                return;

            Elapsed += delta;
            if (Elapsed >= Interval && !IsPending)
                RequestAsync().Forget();
        }

        private async UniTaskVoid RequestAsync()
        {
            IsPending = true;
            try
            {
                await m_Flow.Request(SaveGameRequest.Autosave());
            }
            finally
            {
                IsPending = false;
                Elapsed = 0d;
            }
        }

        private void HandleSaved(SaveSlotInfo slot)
        {
            Reset();
        }

        private void Reset()
        {
            Elapsed = 0d;
        }
    }
}
