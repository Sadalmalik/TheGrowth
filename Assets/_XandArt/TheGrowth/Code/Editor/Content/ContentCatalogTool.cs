using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Content;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using UnityEditor;

namespace TheGrowth.EditorTools.Content
{
    // Реестр контента проекта для инспекторов: теги, переменные, конфиги, ID файлов скриптов; реестра нет - пусто
    public static class ContentCatalogTool
    {
        public static TagCatalog LoadTags()
        {
            var registry = LoadRegistry();
            return registry != null ? TagCatalog.FromContent(registry) : new TagCatalog(Array.Empty<TagDeclarations>());
        }

        public static VariableCatalog LoadVariables()
        {
            return new VariableCatalog(LoadAssets<VariableDeclarations>());
        }

        public static HashSet<string> LoadScriptIds()
        {
            var registry = LoadRegistry();
            var ids = registry != null ? registry.Scripts.Select(script => script.Id) : Enumerable.Empty<string>();
            return new HashSet<string>(ids, StringComparer.Ordinal);
        }

        // Конфиги типа в порядке реестра
        public static IReadOnlyList<T> LoadAssets<T>() where T : ContentAsset
        {
            var registry = LoadRegistry();
            return registry != null ? registry.Assets.OfType<T>().ToList() : new List<T>();
        }

        // У нового конфига ID еще пустой
        public static string GetName(ContentAsset asset)
        {
            return string.IsNullOrEmpty(asset.Id) ? asset.name : asset.Id;
        }

        private static ContentRegistry LoadRegistry()
        {
            return AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
        }
    }
}
