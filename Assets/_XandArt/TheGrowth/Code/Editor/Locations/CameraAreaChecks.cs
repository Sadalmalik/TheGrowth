using System;
using System.Collections.Generic;
using System.Linq;
using TheGrowth.Presentation.Locations;
using UnityEngine;

namespace TheGrowth.EditorTools.Locations
{
    /// <summary>
    /// Проверки областей сцены локации (<see cref="CameraArea"/>) для валидатора контента: у нескольких областей имена есть и
    /// не повторяются, камера смотрит на плоскость области, у своей камеры есть место объектов экрана.
    /// </summary>
    public static class CameraAreaChecks
    {
        // Между взглядом камеры и нормалью плоскости: дальше указатель почти не попадает в плоскость
        private const float MaxLookAngle = 60f;

        public static List<string> Check(IReadOnlyList<CameraArea> areas, LocationCamera defaultCamera)
        {
            var errors = new List<string>();
            foreach (var area in areas)
            {
                if (areas.Count > 1 && string.IsNullOrEmpty(area.Id))
                    errors.Add($"area '{area.name}' has no id: a scene with several areas needs an id for each");

                bool hasOwnCamera = area.Camera != null;
                if (hasOwnCamera && CheckScreenNode(area.Camera) is { } nodeError)
                    errors.Add($"area '{area.name}': {nodeError}");

                var camera = hasOwnCamera ? area.Camera : defaultCamera;
                if (camera != null && CheckLook(area, camera) is { } lookError)
                    errors.Add(lookError);
            }

            var groups = areas.Where(area => !string.IsNullOrEmpty(area.Id)).GroupBy(area => area.Id);
            foreach (var group in groups.Where(group => group.Count() > 1))
            {
                var names = string.Join(", ", group.Select(area => $"'{area.name}'"));
                errors.Add($"area id '{group.Key}' is used by several areas: {names}");
            }

            return errors;
        }

        // Область камеру не поворачивает: угол зависит только от префаба и поворота области
        private static string CheckLook(CameraArea area, LocationCamera camera)
        {
            var angle = Vector3.Angle(camera.Camera.transform.forward, -area.transform.up);
            return angle <= MaxLookAngle
                ? null
                : FormattableString.Invariant(
                    $"area '{area.name}': camera '{camera.name}' looks along the plane of the area ({angle:0} degrees from its normal, max {MaxLookAngle:0}): rotate the area or set its own camera");
        }

        // Место объектов экрана на префабе камеры; null - ошибок нет
        public static string CheckScreenNode(LocationCamera camera)
        {
            var node = camera.ScreenNode;
            if (node == null)
                return $"camera prefab '{camera.name}' has no screen node";

            var distance = node.localPosition.z;
            var near = camera.Camera.nearClipPlane;
            return distance > near
                ? null
                : FormattableString.Invariant(
                    $"camera prefab '{camera.name}': the screen node is at distance {distance} (local z), must be greater than the near clip plane {near}. Set only this distance: the scale of the node is calculated from it");
        }
    }
}
