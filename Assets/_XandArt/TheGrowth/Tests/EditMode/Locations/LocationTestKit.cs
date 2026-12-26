using System.Collections.Generic;
using TheGrowth.Game.Flow;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Locations;
using TheGrowth.Tests.EditMode.Content;
using TheGrowth.Tests.Support;
using UnityEditor;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Locations
{
    // Конфиги локаций в памяти и "сцены" локаций - корневые объекты в памяти с уничтожением в Dispose
    public sealed class LocationTestKit
    {
        private const string HandPath = "Assets/_XandArt/TheGrowth/Prefabs/Expedition/Hand.prefab";
        private const string HubScreenPath = "Assets/_XandArt/TheGrowth/Prefabs/Locations/HubScreen.prefab";
        private const string CameraPath = "Assets/_XandArt/TheGrowth/Prefabs/Locations/LocationCamera.prefab";

        private readonly List<GameObject> m_Objects = new List<GameObject>();

        public static LocationModel Location(
            ContentTestKit kit,
            string id,
            string sceneName,
            LocationType type = LocationType.Hub)
        {
            var location = kit.Asset<LocationModel>(id);
            var serialized = new SerializedObject(location);
            serialized.FindProperty("m_SceneName").stringValue = sceneName;
            serialized.FindProperty("m_Type").intValue = (int)type;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return location;
        }

        public static GameConfig Config(ContentTestKit kit, string id, LocationModel startLocation)
        {
            var config = kit.Asset<GameConfig>(id);
            var serialized = new SerializedObject(config);
            serialized.FindProperty("m_StartLocation").objectReferenceValue = startLocation;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        // Для входа в локацию любого типа, камера - из проекта. Рука и инвентарь - по запросу: их картам нужен CardViewConfig
        public static LocationViewConfig Views(ContentTestKit kit, bool hasHand = false, bool hasInventory = false)
        {
            var hubScreen = hasInventory ? AssetDatabase.LoadAssetAtPath<GameObject>(HubScreenPath) : null;
            var hand = hasHand ? AssetDatabase.LoadAssetAtPath<GameObject>(HandPath) : null;
            var camera = AssetDatabase.LoadAssetAtPath<LocationCamera>(CameraPath);
            var config = kit.Asset<LocationViewConfig>("LocationViewConfig");
            config.Set(
                new LocationViewEntry(LocationType.Hub, camera, hubScreen),
                new LocationViewEntry(LocationType.Expedition, camera, hand));
            return config;
        }

        // Объект в памяти; корневые уничтожаются в Dispose, дочерние - вместе с родителем
        public GameObject Object(string name, Transform parent = null, bool active = true)
        {
            var gameObject = new GameObject(name);
            if (parent == null)
                m_Objects.Add(gameObject);
            else
                gameObject.transform.SetParent(parent, false);

            gameObject.SetActive(active);
            return gameObject;
        }

        public static LocationTestBehaviour Behaviour(GameObject gameObject, string id, List<string> journal)
        {
            var behaviour = gameObject.AddComponent<LocationTestBehaviour>();
            behaviour.Id = id;
            behaviour.Journal = journal;
            return behaviour;
        }

        // "Сцена" локации: корень с LocationRoot и поведением id, второй корневой объект без них
        public GameObject[] Scene(string id, List<string> journal, bool withRoot = true, bool throwOnInit = false)
        {
            var root = Object(id);
            if (withRoot)
                root.AddComponent<LocationRoot>();

            Behaviour(root, id, journal).ThrowOnInit = throwOnInit;
            return new[] { root, Object(id + "_other") };
        }

        public static void Destroy(IEnumerable<GameObject> objects)
        {
            foreach (var gameObject in objects)
            {
                if (gameObject != null)
                    UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        public void Dispose()
        {
            Destroy(m_Objects);
            m_Objects.Clear();
        }
    }
}
