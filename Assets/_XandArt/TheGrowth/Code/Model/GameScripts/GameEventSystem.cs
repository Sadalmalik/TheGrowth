using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.GameScripts
{
    /// <summary>
    /// Игровые события в скриптах (система сессии, без состояния). Событие - секция с его именем (<see cref="GameEvents"/>) в
    /// общем файле <c>Game.script</c> (E09 - затем скрипт текущего шага сюжета). Файла или секции нет - ничего. Секция -
    /// отдельный запуск исполнителя (<see cref="ScriptRunner.Run"/>): ошибка в ней логируется и не прерывает вызывающего.
    /// Данные события (<c>expedition won</c>) - в контексте запуска. Вызов внутри запуска кода (<see cref="ScriptRunner.RunCode"/>: раскладка, действие игрока) - одна
    /// активность исполнителя с ним: точки сохранения между скриптами события и действия нет.
    /// </summary>
    public sealed class GameEventSystem : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private ScriptRunner m_Runner;

        [Inject]
        private IScriptLibrary m_Library;
#pragma warning restore CS0649

        /// <summary>
        /// Вызвать событие: секция <paramref name="name"/> (константа <see cref="GameEvents"/>) файла событий. E09: после общего
        /// файла - скрипт текущего шага сюжета (<c>&lt;StoryStep&gt;.script</c>).
        /// </summary>
        /// <param name="data">Данные события в контексте запуска (например, итог экспедиции).</param>
        public UniTask Invoke(string name, params IContextData[] data)
        {
            if (!m_Library.TryGetFile(GameEvents.ScriptId, out var file) || !file.TryGetSection(name, out _))
                return UniTask.CompletedTask;

            return m_Runner.Run(file, name, m_Runner.RootContext.With(data));
        }
    }
}
