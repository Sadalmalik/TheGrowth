using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.EditorTools.Entities;
using TheGrowth.Presentation.Locations;
using TheGrowth.Presentation.SceneObjects;
using UnityEngine;

namespace TheGrowth.EditorTools.SceneObjects
{
    // Вьюхи объектов сцены: под корнем локации, конфиг нужного вида, пара "конфиг + место" не повторяется, наведение настроено
    public static class SceneObjectViewChecks
    {
        public static List<string> Check(IEnumerable<SceneObjectView> views)
        {
            var errors = new List<string>();
            var shown = new Dictionary<(EntityModel, string), SceneObjectView>();
            foreach (var view in views)
            {
                // Инициализируются только поведения под корнем: такая вьюха не подключится и будет видна всегда
                if (view.GetComponentInParent<LocationRoot>(includeInactive: true) == null)
                    errors.Add($"scene object view '{view.name}' is not under a {nameof(LocationRoot)}");

                if (CheckHover(view) is { } hoverError)
                    errors.Add($"scene object view '{view.name}' {hoverError}");

                if (view.Model == null)
                {
                    errors.Add($"scene object view '{view.name}' has no config");
                    continue;
                }

                errors.AddRange(
                    ModelKindChecks.Check(view).Select(problem => $"scene object view '{view.name}': {problem.Message}"));

                var place = view.Place ?? string.Empty;
                if (shown.TryAdd((view.Model, place), view))
                    continue;

                var other = shown[(view.Model, place)];
                errors.Add(
                    $"scene object views '{other.name}' and '{view.name}' show '{view.Model.Id}' in the same place '{place}'");
            }

            return errors;
        }

        // Без коллайдера указатель объекта не видит; выключенный коллайдер не считается
        public static bool HasCollider(Component component)
        {
            return component.GetComponentsInChildren<Collider>(includeInactive: true).Any(collider => collider.enabled);
        }

        private static string CheckHover(SceneObjectView view)
        {
            return view.HasHover && !HasCollider(view)
                ? "reacts to the pointer, but has no collider"
                : CheckPicture(view.Picture);
        }

        // Движение узла заканчивается масштабом 1; null - ошибок или самого наведения нет
        public static string CheckPicture(PictureHover picture)
        {
            if (picture == null)
                return null;

            var node = picture.Node;
            if (node == null)
                return $"has a {nameof(PictureHover)} without a node";

            if (node.localScale != Vector3.one)
                return "has a hover node with scale: set the scale on the picture under the node";

            return node.GetComponentInChildren<Collider>(includeInactive: true) != null
                ? "has a collider under the hover node: put the collider on the view"
                : null;
        }
    }
}
