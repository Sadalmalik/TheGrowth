using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using UnityEngine;

namespace TheGrowth.Model.SceneObjects
{
    // Объект сцены, чей скрипт выполняется: [active object]
    public sealed class ActiveObject : IContextData
    {
        public ActiveObject(Entity entity)
        {
            Entity = entity;
        }

        public Entity Entity { get; }
    }

    [Script("active_object", "active object")]
    [ScriptInfo(
        ScriptCategory.Context,
        "Объект сцены, чей скрипт выполняется, — в том числе в секции, вызванной через call. В скриптах карт и в Game.script — пусто.")]
    public sealed class ActiveObjectEvaluator : Evaluator<Entity>
    {
        public override Entity Evaluate(ScriptContext context)
        {
            return context.GetOptional<ActiveObject>()?.Entity;
        }
    }

    [Script("scene_object", "object [Model]")]
    [ScriptInfo(
        ScriptCategory.Context,
        "Объект сцены по его конфигу: персонаж или предмет. Есть всю игру, даже когда его сцена не загружена.")]
    public sealed class SceneObjectEvaluator : Evaluator<Entity>
    {
        [ModelKind(EntityKind.SceneObject)]
        public EntityModel Model;

        public override Entity Evaluate(ScriptContext context)
        {
            return context.Get<SceneObjectSystem>().Find(Model);
        }
    }

    // Пустой объект - ничего; сущность другого вида - ничего, предупреждение в лог
    [Script("place_object", "place [Target] in [Place]")]
    [ScriptInfo(
        ScriptCategory.Game,
        "Переносит объект сцены: видны только его вьюхи с этим местом. Пустое место (\"\") — видны все. Сохраняется.")]
    public sealed class PlaceSceneObject : InstantCommand
    {
        public Evaluator<Entity> Target;
        public string Place;

        protected override void Run(ScriptContext context)
        {
            var target = Target.Evaluate(context);
            if (target == null)
                return;

            if (target.TryGet(out SceneObject sceneObject))
                sceneObject.SetPlace(Place);
            else
                Debug.LogWarning($"[Objects] {Location}: place: {target} is not a scene object, the command does nothing");
        }
    }
}
