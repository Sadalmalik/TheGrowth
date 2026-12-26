using System;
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
            var scope = m_Locations.Scope;
            var scripts = new List<Func<UniTask>>();
            if (m_Library.TryGetFile(GameEvents.ScriptId, out ScriptFile file) && file.TryGetSection(name, out _))
                scripts.Add(() => m_Runner.Run(file, name, m_Runner.RootContext.With(data), scope));

            foreach (var entity in m_Objects.Objects)
            {
                if (m_Objects.HasHook(entity, name))
                    scripts.Add(() => m_Objects.InvokeHook(entity, name, data));
            }

            if (scripts.Count == 0)
                return UniTask.CompletedTask;

            return m_Runner.RunCode($"game event {name}", _ => RunAll(scripts, scope), token: scope);
        }

        private static async UniTask RunAll(List<Func<UniTask>> scripts, CancellationToken scope)
        {
            foreach (var script in scripts)
            {
                if (scope.IsCancellationRequested)
                    return;

                await script();
            }
        }
    }
}
