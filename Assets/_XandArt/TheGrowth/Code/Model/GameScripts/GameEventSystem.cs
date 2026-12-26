using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.Locations;
using TheGrowth.Model.SceneObjects;

namespace TheGrowth.Model.GameScripts
{
    /// <summary>
    /// Игровые события в скриптах (система сессии, без состояния). Событие - секция с его именем (<see cref="GameEvents"/>)
    /// в общем файле <c>Game.script</c>, затем (E09) в скрипте текущего шага сюжета, затем в скриптах объектов сцены по
    /// порядку <see cref="SceneObjectSystem.Objects"/>, с <c>[active object]</c>. Файла или секции нет - ничего. Секция -
    /// отдельный запуск исполнителя (<see cref="ScriptRunner.Run"/>), следующая ждёт предыдущую: ошибка в ней логируется и
    /// не прерывает ни остальные, ни вызывающего. Данные события (<c>expedition won</c>) - в контексте запуска. Все скрипты
    /// события - одна активность исполнителя (<see cref="ScriptRunner.RunCode"/>), вместе с раскладкой или действием
    /// игрока, если событие вызвано из них: точки сохранения между скриптами нет, и <c>autosave</c> в <c>Game.script</c>
    /// пишет состояние после скриптов объектов. Выход из локации отменяет идущий скрипт, следующие не запускаются
    /// (<see cref="LocationSystem.Scope"/>).
    /// </summary>
    public sealed class GameEventSystem : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private ScriptRunner m_Runner;

        [Inject]
        private IScriptLibrary m_Library;

        [Inject]
        private SceneObjectSystem m_Objects;

        [Inject]
        private LocationSystem m_Locations;
#pragma warning restore CS0649

        /// <summary>
        /// Вызвать событие: секция <paramref name="name"/> (константа <see cref="GameEvents"/>) файла событий и скриптов
        /// объектов сцены. E09: после общего файла - скрипт текущего шага сюжета (<c>&lt;StoryStep&gt;.script</c>).
        /// </summary>
        /// <param name="data">Данные события в контексте запуска (например, итог экспедиции).</param>
        public UniTask Invoke(string name, params IContextData[] data)
        {
            var root = m_Runner.RootContext.With(data);
            var scripts = new List<EventScript>();
            AddScript(scripts, GameEvents.ScriptId, name, root);
            foreach (var entity in m_Objects.Objects)
                AddScript(scripts, entity.Model.ScriptId, name, root.With(new ActiveObject(entity)));

            if (scripts.Count == 0)
                return UniTask.CompletedTask;

            var scope = m_Locations.Scope;
            return m_Runner.RunCode($"game event {name}", _ => RunAll(scripts, name, scope), token: scope);
        }

        private void AddScript(List<EventScript> scripts, string scriptId, string section, ScriptContext context)
        {
            if (string.IsNullOrEmpty(scriptId) || !m_Library.TryGetFile(scriptId, out ScriptFile file))
                return;

            if (file.TryGetSection(section, out _))
                scripts.Add(new EventScript(file, context));
        }

        private async UniTask RunAll(List<EventScript> scripts, string section, CancellationToken scope)
        {
            foreach (var script in scripts)
                await m_Runner.Run(script.File, section, script.Context, scope);
        }

        private readonly struct EventScript
        {
            public readonly ScriptFile File;
            public readonly ScriptContext Context;

            public EventScript(ScriptFile file, ScriptContext context)
            {
                File = file;
                Context = context;
            }
        }
    }
}
