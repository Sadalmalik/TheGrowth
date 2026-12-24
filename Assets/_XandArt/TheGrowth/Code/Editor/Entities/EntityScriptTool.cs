using System;
using System.IO;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Scripting;
using TheGrowth.EditorTools.Content;
using UnityEditor;

namespace TheGrowth.EditorTools.Entities
{
    // Файл скрипта конфига сущности: <имя ассета>.script рядом с ассетом; привязку пишет сборка реестра контента
    public static class EntityScriptTool
    {
        // Файла нет - null
        public static string Find(EntityModel model)
        {
            var path = GetPath(model);
            return path != null && AssetDatabase.AssetPathExists(path) ? path : null;
        }

        // Почему у конфига не может быть файла скрипта; null - может
        public static string GetCreateBlocker(EntityModel model)
        {
            var path = GetPath(model);
            if (path == null)
                return "Only an entity with its own asset file can have a script";

            var id = ScriptParser.GetFileId(path);
            return ScriptSyntax.IsIdentifier(id)
                ? null
                : $"Asset name '{id}' is not an identifier (letters, digits, '_', not starting with a digit): rename the asset";
        }

        // Пустой файл; файл есть, но еще не импортирован - только импорт. Импорт запускает сборку реестра
        public static string Create(EntityModel model)
        {
            var blocker = GetCreateBlocker(model);
            if (blocker != null)
                throw new InvalidOperationException($"Can't create a script file for {model}: {blocker}");

            var path = GetPath(model);
            if (!File.Exists(path))
                File.WriteAllText(path, string.Empty);

            AssetDatabase.ImportAsset(path);
            return path;
        }

        // У вложенного конфига и конфига не из ассета файла скрипта быть не может
        private static string GetPath(EntityModel model)
        {
            return AssetDatabase.IsMainAsset(model) ? ContentRegistryBuilder.GetScriptPath(model) : null;
        }
    }
}
