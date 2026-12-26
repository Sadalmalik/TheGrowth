using System;
using System.Collections.Generic;
using TheGrowth.Architecture.IOC;
using TheGrowth.Core.Content;
using TheGrowth.Model.Locations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Области сцены (<see cref="CameraArea"/>) и их камеры. При входе в локацию создаёт под её корнем камеру каждой области, а
    /// под текущей камерой - объекты экрана: префабы из области и <see cref="LocationViewConfig"/>. Активна одна камера -
    /// текущей области: из сейва (<see cref="LocationSystem.Area"/>) или первой в сцене. Регистрируется до
    /// <see cref="LocationRoot"/>: корень собирает поведения уже вместе с созданными. Созданное уходит вместе со сценой.
    /// </summary>
    public sealed class LocationAreas : SharedObject
    {
        private readonly List<LocationCamera> m_Cameras = new List<LocationCamera>();

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private IContentRegistry m_Content;

        [Inject]
        private LocationSystem m_Locations;

        [Inject]
        private LocationRoot m_Root;
#pragma warning restore CS0649

        // null - объектов экрана нет
        private Transform m_Screen;

        public LocationCamera Camera { get; private set; }

        public CameraArea Current => Camera.Area;

        // Область, в которой находится игрок; null - из текущей уходят
        public CameraArea Active { get; private set; }

        public event Action ActiveChanged;

        public override void Init()
        {
            var entry = m_Content.GetSingle<LocationViewConfig>().GetEntry(m_Root.Scope.Model.Type);
            foreach (var area in GetAreas())
            {
                var prefab = area.Camera != null ? area.Camera : entry.Camera;
                m_Cameras.Add(CreateCamera(prefab, area));
            }

            Camera = FindStartCamera();
            Active = Current;
            foreach (var camera in m_Cameras)
                camera.gameObject.SetActive(camera == Camera);

            if (entry.Screen != null)
                m_Screen = CreateScreen(entry.Screen, Camera);
        }

        // Областей нет - неподвижная камера в начале координат, для хаба это нормально
        private CameraArea[] GetAreas()
        {
            var areas = m_Root.GetComponentsInChildren<CameraArea>(includeInactive: true);
            if (areas.Length > 0)
                return areas;

            var model = m_Root.Scope.Model;
            if (model.Type == LocationType.Expedition)
                Debug.LogWarning(
                    $"[Locations] '{model.Id}' has no {nameof(CameraArea)}, add it under the root of scene '{model.SceneName}'",
                    m_Root);

            var area = new GameObject("Camera Area").AddComponent<CameraArea>();
            area.transform.SetParent(m_Root.transform, worldPositionStays: false);
            area.Set(id: null, Vector2.zero, Vector2.zero);
            return new[] { area };
        }

        private LocationCamera CreateCamera(LocationCamera prefab, CameraArea area)
        {
            var camera = Object.Instantiate(prefab, m_Root.transform);
            camera.name = prefab.name;
            camera.Initialize(area);
            return camera;
        }

        private LocationCamera FindStartCamera()
        {
            var start = m_Cameras[0];
            var saved = m_Locations.Area;
            if (string.IsNullOrEmpty(saved))
                return start;

            var camera = Find(saved);
            if (camera != null)
                return camera;

            Debug.LogWarning(
                $"[Locations] Area '{saved}' from the save is not in scene '{m_Root.Scope.Model.SceneName}', using '{start.Area.Id}'",
                m_Root);
            return start;
        }

        private static Transform CreateScreen(GameObject prefab, LocationCamera camera)
        {
            var screen = Object.Instantiate(prefab, camera.ScreenNode);
            screen.name = prefab.name;
            return screen.transform;
        }

        // null - такой области в сцене нет
        private LocationCamera Find(string areaId)
        {
            return m_Cameras.Find(camera => camera.Area.Id == areaId);
        }

        public bool Contains(string areaId)
        {
            return Find(areaId) != null;
        }

        // Начат уход из текущей области, камера еще прежняя; закончит его SwitchTo
        public void Leave()
        {
            SetActive(null);
        }

        private void SetActive(CameraArea area)
        {
            if (Active == area)
                return;

            Active = area;
            ActiveChanged?.Invoke();
        }

        // Объекты экрана переходят под камеру этой области; камера стоит там, где ее оставили
        public void SwitchTo(string areaId)
        {
            var previous = Camera;
            Camera = Find(areaId);

            // До смены родителя: объекты экрана не должны выключаться
            Camera.gameObject.SetActive(true);
            if (m_Screen != null)
                m_Screen.SetParent(Camera.ScreenNode, worldPositionStays: false);

            if (previous != Camera)
                previous.gameObject.SetActive(false);

            SetActive(Current);
        }
    }
}
