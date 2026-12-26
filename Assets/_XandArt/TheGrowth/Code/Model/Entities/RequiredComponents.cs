using System;
using System.Collections.Generic;
using TheGrowth.Core.Entities;
using TheGrowth.Model.SceneObjects;

namespace TheGrowth.Model.Entities
{
    /// <summary>
    /// Обязательные компоненты видов сущностей - единственное их описание. По нему пресеты создания добавляют компоненты,
    /// инспектор конфига не даёт их удалить, сборка реестра контента дописывает недостающие во все конфиги вида (если
    /// описание изменилось), реестр сущностей сообщает о недостающих. Описание в Model: здесь конкретные компоненты карты и
    /// объекта сцены; обязательный компонент из слоя выше (визуал, Presentation) сюда добавить нельзя - тогда описание
    /// переедет в редакторский код.
    /// </summary>
    public static class RequiredComponents
    {
        private static readonly Type[] Card = { typeof(CardBrainSettings) };
        private static readonly Type[] SceneObject = { typeof(SceneObjectSettings) };

        // Типы настроек обязательных компонентов вида
        public static IReadOnlyList<Type> Get(EntityKind kind)
        {
            return kind switch
            {
                EntityKind.Card => Card,
                EntityKind.SceneObject => SceneObject,
                _ => Type.EmptyTypes,
            };
        }

        public static bool IsRequired(EntityKind kind, Type settingsType)
        {
            foreach (var type in Get(kind))
            {
                if (type == settingsType)
                    return true;
            }

            return false;
        }

        // Обязательные компоненты вида конфига, которых в нем нет (сравнение по точному типу настроек)
        public static List<Type> GetMissing(EntityModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            var missing = new List<Type>();
            foreach (var type in Get(model.Kind))
            {
                if (!Contains(model, type))
                    missing.Add(type);
            }

            return missing;
        }

        private static bool Contains(EntityModel model, Type type)
        {
            foreach (var settings in model.Components)
            {
                if (settings != null && settings.GetType() == type)
                    return true;
            }

            return false;
        }
    }
}
