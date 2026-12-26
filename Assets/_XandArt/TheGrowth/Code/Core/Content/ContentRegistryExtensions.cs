using System;

namespace TheGrowth.Core.Content
{
    public static class ContentRegistryExtensions
    {
        // Конфиг, который в проекте ровно один (проверяет валидатор контента); нет - InvalidOperationException
        public static T GetSingle<T>(this IContentRegistry content) where T : ContentAsset
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));

            var configs = content.GetAll<T>();
            return configs.Count > 0 && configs[0] != null
                ? configs[0]
                : throw new InvalidOperationException($"No {typeof(T).Name} in the content registry");
        }
    }
}
