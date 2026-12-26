using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TheGrowth.Core.Entities;
using UnityEditor;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Компоненты конфига, тип которых пропал (переименован без <c>[MovedFrom]</c>, удалён). В списке такой компонент - null, его
    /// данные Unity хранит отдельно и при записи ассета возвращает по номеру в списке: пока номер прежний, данные целы.
    /// </summary>
    public static class MissingComponentTool
    {
        // Номера: Unity не сообщает, какой null - пропавший тип, поэтому при пропавших типах пропавшим считается каждый
        public static List<int> Find(EntityModel model)
        {
            var missing = new List<int>();
            if (!EditorUtility.IsPersistent(model) || !SerializationUtility.HasManagedReferencesWithMissingTypes(model))
                return missing;

            for (var i = 0; i < model.Components.Count; i++)
            {
                if (model.Components[i] == null)
                    missing.Add(i);
            }

            return missing;
        }

        /// <summary>
        /// Тип компонента <paramref name="index"/> из файла ассета - только для показа. false - тип неизвестен: в файле на этом
        /// месте другой компонент (список изменён после записи) или компонент пуст.
        /// </summary>
        public static bool TryGetType(EntityModel model, int index, out ManagedReferenceMissingType type)
        {
            var ids = ReadComponentIds(model);
            type = SerializationUtility.GetManagedReferencesWithMissingTypes(model)
                .FirstOrDefault(item => index < ids.Count && item.referenceId == ids[index]);
            return type.className != null;
        }

        // rid компонентов по порядку из YAML ассета
        private static List<long> ReadComponentIds(EntityModel model)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(model, out _, out long fileId);
            var text = File.ReadAllText(AssetDatabase.GetAssetPath(model));
            var list = $@"  {EntityModelFields.Components}:\r?\n(?:  - rid: (-?\d+)\r?\n)+";
            var pattern = $@"^--- !u!114 &{fileId}\r?\n(?:(?!---).*\n)*?{list}";
            return Regex.Match(text, pattern, RegexOptions.Multiline)
                .Groups[1]
                .Captures
                .Select(capture => long.Parse(capture.Value, CultureInfo.InvariantCulture))
                .ToList();
        }

        public static string GetTypeName(ManagedReferenceMissingType type)
        {
            return string.IsNullOrEmpty(type.namespaceName) ? type.className : $"{type.namespaceName}.{type.className}";
        }
    }
}
