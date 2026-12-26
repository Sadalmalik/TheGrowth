using System;
using TheGrowth.Core.Content;

namespace TheGrowth.EditorTools.Content
{
    // Проверка ID одного конфига: задан и идентификатор. Дубли ищет ContentValidator
    public static class ContentIdChecks
    {
        private const string IdField = "m_Id";

        // null - ошибки нет
        public static ConfigProblem? Check(ContentAsset asset)
        {
            if (asset == null)
                throw new ArgumentNullException(nameof(asset));

            var type = asset.GetType().Name;
            if (string.IsNullOrEmpty(asset.Id))
                return new ConfigProblem(ContentErrorKind.EmptyId, $"{type} has empty id", IdField);

            if (ContentAsset.IsValidId(asset.Id))
                return null;

            return new ConfigProblem(
                ContentErrorKind.InvalidId,
                $"{type} id '{asset.Id}' is not an identifier (letters, digits, '_', not starting with a digit)",
                IdField);
        }
    }
}
