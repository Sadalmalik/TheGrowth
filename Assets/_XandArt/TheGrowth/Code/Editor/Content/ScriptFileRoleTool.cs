using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.Model.GameScripts;

namespace TheGrowth.EditorTools.Content
{
    // Роль файла скрипта - одна для проверки контента и редактора
    public static class ScriptFileRoleTool
    {
        /// <param name="assets">Весь контент: на файл сущности ссылается <see cref="EntityModel.ScriptId"/>.</param>
        public static ScriptFileRole GetRole(IEnumerable<ContentAsset> assets, string fileId, ScriptFileKind kind)
        {
            if (kind != ScriptFileKind.Script)
                return ScriptFileRole.Library;

            if (fileId == GameEvents.ScriptId)
                return ScriptFileRole.GameEvents;

            var entity = assets.OfType<EntityModel>().FirstOrDefault(model => model.ScriptId == fileId);
            if (entity == null)
                return ScriptFileRole.Library;

            return entity.Kind == EntityKind.SceneObject ? ScriptFileRole.SceneObject : ScriptFileRole.Entity;
        }
    }
}
