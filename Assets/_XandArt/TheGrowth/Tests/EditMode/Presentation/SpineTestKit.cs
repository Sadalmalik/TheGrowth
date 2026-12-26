using System;
using System.Linq;
using Spine.Unity;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.SpineModels;
using TheGrowth.Tests.EditMode.Cards;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Карта с маленькой моделью Spine для тестов: префаб карты с моделью проекта, модель - белый прямоугольник больше карты
    /// (слот <c>body</c>) с секундными анимациями <see cref="Animations"/>. Время в EditMode не идёт, модель двигает
    /// <see cref="Advance"/>.
    /// </summary>
    public sealed class SpineTestKit : IDisposable
    {
        public static readonly string[] Animations = { "Idle", "Idle_2", "Select", "Inspect", "Action_1", "Action_2" };

        private const string PrefabPath = "Assets/_XandArt/TheGrowth/Prefabs/Cards/CardView_Spine.prefab";
        private const string ShaderName = "Universal Render Pipeline/Spine/Skeleton";
        private const string Atlas = "body.png\nsize:4,4\nfilter:Linear,Linear\nbody\nbounds:0,0,4,4\n";

        private readonly Texture2D m_Texture;
        private readonly Material m_Material;
        private readonly SpineAtlasAsset m_AtlasAsset;

        // Вместо префаба: карты создаются его копированием
        public CardView Prefab { get; }

        public SpineTestKit(params string[] missing)
        {
            m_Texture = new Texture2D(4, 4) { name = "body" };
            m_Texture.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
            m_Texture.Apply();
            m_Material = new Material(Shader.Find(ShaderName));
            m_AtlasAsset = SpineAtlasAsset.CreateRuntimeInstance(
                new TextAsset(Atlas),
                new[] { m_Texture },
                m_Material,
                initialize: true);
            Prefab = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CardView>(PrefabPath));
            Prefab.name = "SpineCard";
            // Чтобы образец не попал в кадр тестов
            Prefab.transform.position = Vector3.one * 1000f;
            SetModel(Prefab.Spine, CreateData(missing));
            SetIdle("Idle");
        }

        private SkeletonDataAsset CreateData(string[] missing)
        {
            var animations = Animations.Except(missing).Select(
                name => $"\"{name}\":{{\"bones\":{{\"root\":{{\"translate\":[{{\"x\":0}},{{\"time\":1,\"x\":1}}]}}}}}}");
            var json =
                "{\"skeleton\":{\"hash\":\"test\",\"spine\":\"4.3.00\",\"width\":700,\"height\":1000}," +
                "\"bones\":[{\"name\":\"root\"}]," +
                "\"slots\":[{\"name\":\"body\",\"bone\":\"root\",\"attachment\":\"body\"}]," +
                "\"skins\":[{\"name\":\"default\",\"attachments\":{\"body\":{\"body\":{\"width\":700,\"height\":1000}}}}]," +
                $"\"animations\":{{{string.Join(",", animations)}}}}}";
            var data = SkeletonDataAsset.CreateRuntimeInstance(
                new TextAsset(json),
                new AtlasAssetBase[] { m_AtlasAsset },
                initialize: false);
            data.defaultMix = 0.2f;
            return data;
        }

        private static void SetModel(SpineAnimator spine, SkeletonDataAsset data)
        {
            using var renderer = new SerializedObject(spine.GetComponent<SkeletonRenderer>());
            renderer.FindProperty("skeletonDataAsset").objectReferenceValue = data;
            renderer.ApplyModifiedPropertiesWithoutUndo();
        }

        public void RemoveModel()
        {
            SetModel(Prefab.Spine, null);
        }

        // Вьюха больше не знает о своем аниматоре
        public void UnlinkAnimator()
        {
            using var view = new SerializedObject(Prefab);
            view.FindProperty("m_Spine").objectReferenceValue = null;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        public void SetIdle(string idle)
        {
            using var spine = new SerializedObject(Prefab.Spine);
            spine.FindProperty("m_InitialIdle").stringValue = idle;
            spine.ApplyModifiedPropertiesWithoutUndo();
        }

        public void HideSlot(string slotName)
        {
            using var spine = new SerializedObject(Prefab.Spine);
            var slots = spine.FindProperty("m_HiddenSlots");
            slots.arraySize = 1;
            slots.GetArrayElementAtIndex(0).stringValue = slotName;
            spine.ApplyModifiedPropertiesWithoutUndo();
        }

        // Конфиг карты с этой моделью в реестре набора
        public EntityModel Model(CardTestKit kit, string id)
        {
            var model = kit.Model(id, null);
            model.ComponentList.Add(new CardVisualSettings(null, null, null, null, Prefab));
            return model;
        }

        public static SkeletonAnimation Skeleton(CardView view)
        {
            return view.Spine.GetComponent<SkeletonAnimation>();
        }

        // Текущая анимация; крутится - с * в конце
        public static string Current(CardView view)
        {
            return Current(view.Spine);
        }

        public static string Current(SpineAnimator spine)
        {
            var entry = spine.GetComponent<SkeletonAnimation>().AnimationState.GetTrack(0);
            return entry == null ? "none" : entry.Animation.Name + (entry.Loop ? "*" : string.Empty);
        }

        public static void Advance(CardView view, float time)
        {
            Advance(view.Spine, time);
        }

        public static void Advance(SpineAnimator spine, float time)
        {
            spine.GetComponent<SkeletonAnimation>().Update(time);
        }

        public void Dispose()
        {
            var data = Prefab.GetComponentInChildren<SkeletonRenderer>().SkeletonDataAsset;
            Object.DestroyImmediate(Prefab.gameObject);
            if (data != null)
                Object.DestroyImmediate(data);

            foreach (var material in m_AtlasAsset.materials)
                Object.DestroyImmediate(material);

            Object.DestroyImmediate(m_AtlasAsset);
            Object.DestroyImmediate(m_Material);
            Object.DestroyImmediate(m_Texture);
        }
    }
}
