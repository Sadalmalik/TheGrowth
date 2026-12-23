using System;
using TheGrowth.Core.Content;
using TheGrowth.Core.Tags;
using TheGrowth.Core.Variables;
using UnityEditor;

namespace TheGrowth.EditorTools.Content
{
    // Теги и переменные из реестра контента проекта для инспекторов; реестра нет - пустой каталог
    public static class ContentCatalogTool
    {
        public static TagCatalog LoadTags()
        {
            var registry = LoadRegistry();
            return registry != null ? TagCatalog.FromContent(registry) : new TagCatalog(Array.Empty<TagDeclarations>());
        }

        public static VariableCatalog LoadVariables()
        {
            var registry = LoadRegistry();
            return registry != null
                ? VariableCatalog.FromContent(registry)
                : new VariableCatalog(Array.Empty<VariableDeclarations>());
        }

        private static ContentRegistry LoadRegistry()
        {
            return AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
        }
    }
}
