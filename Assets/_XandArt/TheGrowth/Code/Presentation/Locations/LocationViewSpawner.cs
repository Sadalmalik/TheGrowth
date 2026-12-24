using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Model.Locations;
using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// При входе в локацию создаёт под её корнем камеру и под камерой - объекты экрана: префабы типа локации из
    /// <see cref="LocationViewConfig"/>. Регистрируется до <see cref="LocationRoot"/>: корень собирает поведения уже вместе с
    /// созданными. Созданное уходит вместе со сценой.
    /// </summary>
    public sealed class LocationViewSpawner : SharedObject
    {
#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private IContentRegistry m_Content;

        [Inject]
        private LocationRoot m_Root;
#pragma warning restore CS0649

        public override void Init()
        {
            var entry = m_Content.GetSingle<LocationViewConfig>().GetEntry(m_Root.Scope.Model.Type);
            var camera = CreateCamera(entry.Camera, FindArea());
            if (entry.Screen != null)
                CreateScreen(entry.Screen, camera);
        }

        // null - камера стоит в начале координат, для хаба это нормально
        private CameraArea FindArea()
        {
            var area = m_Root.GetComponentInChildren<CameraArea>(includeInactive: true);
            var model = m_Root.Scope.Model;
            if (area == null && model.Type == LocationType.Expedition)
                Debug.LogWarning(
                    $"[Locations] '{model.Id}' has no {nameof(CameraArea)}, add it under the root of scene '{model.SceneName}'",
                    m_Root);

            return area;
        }

        private LocationCamera CreateCamera(LocationCamera prefab, CameraArea area)
        {
            var camera = Object.Instantiate(prefab, m_Root.transform);
            camera.name = prefab.name;
            camera.Initialize(area);
            return camera;
        }

        private static void CreateScreen(GameObject prefab, LocationCamera camera)
        {
            var screen = Object.Instantiate(prefab, camera.Camera.transform);
            screen.name = prefab.name;
        }
    }
}
