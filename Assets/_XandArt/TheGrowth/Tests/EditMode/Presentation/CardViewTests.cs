using System.Linq;
using NUnit.Framework;
using TheGrowth.Architecture.ProceduralAnim;
using TheGrowth.Core.Content;
using TheGrowth.Core.Entities;
using TheGrowth.Core.Variables;
using TheGrowth.EditorTools.Cards;
using TheGrowth.EditorTools.Content;
using TheGrowth.Model.Entities;
using TheGrowth.Model.Locations;
using TheGrowth.Presentation.Cards;
using TheGrowth.Presentation.Locations;
using TheGrowth.Tests.EditMode.Cards;
using TheGrowth.Tests.EditMode.Locations;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheGrowth.Tests.EditMode.Presentation
{
    /// <summary>
    /// Вьюха карты (<see cref="CardView"/>) и пул локации (<see cref="CardViewPool"/>) на префабе проекта: слои, заглушка без
    /// вида, число, сторона, повторное использование, свой префаб, снятие подписок; вид карт контента.
    /// </summary>
    public sealed class CardViewTests
    {
        private const string PrefabPath = "Assets/_XandArt/TheGrowth/Prefabs/Cards/CardView.prefab";

        private CardTestKit m_Kit;
        private CardView m_Prefab;
        private Sprite m_Sprite;
        private Sprite m_DefaultBackground;
        private CardSession m_Cards;
        private LocationScope m_Scope;
        private LocationRoot m_Root;

        [SetUp]
        public void SetUp()
        {
            m_Kit = new CardTestKit();
            m_Prefab = AssetDatabase.LoadAssetAtPath<CardView>(PrefabPath);
            m_Sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.zero);
            m_DefaultBackground = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 2f, 2f), Vector2.zero);
            var animations = m_Kit.Content.Track(ScriptableObject.CreateInstance<CardAnimationSet>());
            animations.SetInstant();
            m_Kit.Add(m_Kit.Content.Asset<CardViewConfig>("CardViewConfig"))
                .Set(m_Prefab, animations, m_DefaultBackground);
            m_Kit.Add(LocationTestKit.Views(m_Kit.Content));
        }

        [TearDown]
        public void TearDown()
        {
            m_Scope?.Dispose();
            m_Cards?.Dispose();
            m_Kit.Dispose();
            if (m_Root != null)
                Object.DestroyImmediate(m_Root.gameObject);

            Object.DestroyImmediate(m_Sprite);
            Object.DestroyImmediate(m_DefaultBackground);
        }

        [Test]
        public void Layers_FromVisual_DefaultBackground()
        {
            var model = Visual("Pic", new CardVisualSettings(null, m_Sprite, null));
            var view = CreatePool().Get(Place(model), m_Root.transform);

            Assert.AreSame(m_DefaultBackground, Layer(view, "Background").sprite);
            Assert.AreSame(m_Sprite, Layer(view, "Picture").sprite);
            Assert.IsFalse(Layer(view, "Frame").enabled, "an empty layer is hidden");
            Assert.IsFalse(Text(view, "Stub").gameObject.activeSelf);
            Assert.IsFalse(Text(view, "Number").gameObject.activeSelf);
        }

        // Карта летит с экрана, где она меньше, в слот стола
        [Test]
        public void PlaceAt_DuringMoveFromScreen_FullSize()
        {
            var view = CreatePool().Get(Place(m_Kit.Plain), m_Root.transform);
            var screen = new GameObject("Screen").transform;
            screen.SetParent(m_Root.transform, worldPositionStays: false);
            screen.localScale = Vector3.one * 0.26f;
            view.transform.SetParent(screen, worldPositionStays: false);
            view.transform.SetParent(m_Root.transform, worldPositionStays: true);
            var profile = m_Kit.Content.Track(ScriptableObject.CreateInstance<AnimationProfile>());
            profile.time = 1f;
            var pose = new Pose(Vector3.right, Quaternion.identity);
            view.MoveTo(pose, profile);
            Assert.Less(view.transform.localScale.x, 0.5f);

            view.PlaceAt(pose);

            Assert.AreEqual(Vector3.one, view.transform.localScale);
            Assert.IsTrue(view.IsAt(pose));
        }

        [Test]
        public void Window_MaterialAndOrder_UntilReleased()
        {
            var settings = new CardVisualSettings(null, m_Sprite, m_Sprite, showAsWindow: true, showPictureOverFrame: true);
            var card = Place(Visual("Window", settings));
            var pool = CreatePool();
            var view = pool.Get(card, m_Root.transform);
            var background = Layer(view, "Background");
            var picture = Layer(view, "Picture");
            var frame = Layer(view, "Frame");
            Assert.AreSame(m_Prefab.WindowMaterial, background.sharedMaterial);
            Assert.Greater(picture.sortingOrder, frame.sortingOrder);

            pool.Release(view);
            Assert.AreSame(Layer(m_Prefab, "Background").sharedMaterial, background.sharedMaterial);
            Assert.Less(picture.sortingOrder, frame.sortingOrder);
        }

        // Фон лежит за плоскостью карты, поэтому в окне он сдвигается в сторону камеры
        [TestCase(-2f)]
        [TestCase(2f)]
        public void Window_BackgroundShiftsWithCamera_AnyNodeScale(float cameraX)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("no graphics device");

            var shift = RenderShift(cameraX, 1f);

            Assert.AreEqual(Mathf.Sign(cameraX), Mathf.Sign(shift));
            Assert.Greater(Mathf.Abs(shift), 5f);
            Assert.That(RenderShift(cameraX, 0.4f), Is.EqualTo(shift).Within(1f), "the depth doesn't depend on the node scale");
        }

        // Сдвиг полосы от середины кадра в точках; размер карты от масштаба узла не зависит
        private float RenderShift(float cameraX, float scale)
        {
            var stripe = CreateStripe(35f * scale);
            var material = new Material(m_Prefab.WindowMaterial);
            var target = new RenderTexture(400, 400, 24);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            var layer = new GameObject("Window").AddComponent<SpriteRenderer>();
            try
            {
                material.SetFloat("_Depth", 0.35f);
                material.SetFloat("_Zoom", 1.35f);
                layer.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                layer.transform.localScale = new Vector3(scale, scale, 1f);
                layer.sharedMaterial = material;
                layer.sprite = stripe;

                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.targetTexture = target;
                camera.transform.position = new Vector3(cameraX, 5f, 0f);
                camera.transform.LookAt(Vector3.zero, Vector3.forward);
                camera.Render();
                return FindRed(target) - (target.width - 1) * 0.5f;
            }
            finally
            {
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(layer.gameObject);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(stripe.texture);
                Object.DestroyImmediate(stripe);
            }
        }

        // Красная полоса посередине зеленой карты
        private static Sprite CreateStripe(float pixelsPerUnit)
        {
            var texture = new Texture2D(70, 100);
            for (var x = 0; x < texture.width; x++)
            {
                for (var y = 0; y < texture.height; y++)
                    texture.SetPixel(x, y, x is > 31 and < 38 ? Color.red : Color.green);
            }

            texture.Apply();
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, 70f, 100f),
                Vector2.one * 0.5f,
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
        }

        // Средний столбец красных точек в средней строке
        private static float FindRed(RenderTexture target)
        {
            var image = new Texture2D(target.width, target.height);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            RenderTexture.active = null;

            var center = (float)Enumerable.Range(0, image.width)
                .Where(x => image.GetPixel(x, image.height / 2) is { r: > 0.5f, g: < 0.5f })
                .Average();

            Object.DestroyImmediate(image);
            return center;
        }

        [Test]
        public void Window_ChecksBackground()
        {
            Assert.AreEqual("the window card has no background", GetWindowWarning(null));
            StringAssert.Contains("different sizes", GetWindowWarning(m_DefaultBackground));
            Assert.IsNull(GetWindowWarning(m_Sprite));

            // Удаленный ассет - не null для C#
            var deleted = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.zero);
            Object.DestroyImmediate(deleted);
            Assert.AreEqual("the window card has no background", GetWindowWarning(deleted));
        }

        private string GetWindowWarning(Sprite background)
        {
            var model = m_Kit.Content.Track(ScriptableObject.CreateInstance<EntityModel>());
            model.ComponentList.Add(new CardVisualSettings(background, m_Sprite, m_Sprite, showAsWindow: true));
            return CardVisualChecks.Check(model)
                .Where(problem => problem.IsWarning)
                .Select(problem => problem.Message)
                .FirstOrDefault();
        }

        [Test]
        public void NoVisual_StubWithId()
        {
            var view = CreatePool().Get(Place(m_Kit.Plain), m_Root.transform);

            Assert.AreEqual(m_Kit.Plain.Id, Text(view, "Stub").text);
            Assert.IsTrue(Text(view, "Stub").gameObject.activeSelf);
        }

        [Test]
        public void Number_FollowsVariable_UntilReleased()
        {
            var model = Visual("Num", new CardVisualSettings(null, null, null, "charges"));
            model.VariableList.Add(new EntityVariable("charges", "3"));
            var pool = CreatePool();
            var card = Place(model);
            var charges = m_Kit.Global.Get<VariableCatalog>().Get("charges");
            var view = pool.Get(card, m_Root.transform);
            var number = Text(view, "Number");

            Assert.AreEqual("3", number.text);
            card.Variables.Set(charges, 2);
            Assert.AreEqual("2", number.text);

            pool.Release(view);
            card.Variables.Set(charges, 1);
            Assert.AreEqual("2", number.text, "a released view doesn't listen to the card");
        }

        // charges объявлена, но у карты ее нет
        [TestCase("charges")]
        [TestCase("nothing")]
        public void Number_NotVariableOfCard_NoNumber(string variable)
        {
            var model = Visual("Num", new CardVisualSettings(null, null, null, variable));
            var view = CreatePool().Get(Place(model), m_Root.transform);

            Assert.IsFalse(Text(view, "Number").gameObject.activeSelf);
            StringAssert.Contains(
                $"shows '{variable}'",
                CardVisualChecks.Check(model).First(problem => !problem.IsWarning).Message);
        }

        [Test]
        public void Side_FromCard()
        {
            var pool = CreatePool();
            var card = Place(m_Kit.Plain);

            card.GetRequired<CardBrain>().SetFaceUp(false);
            var view = pool.Get(card, m_Root.transform);

            Assert.Less(Vector3.Dot(view.Flip.up, Vector3.up), -0.99f, "face down");
        }

        [Test]
        public void Release_ReusesView_InInitialState()
        {
            var pool = CreatePool();
            var first = pool.Get(Place(m_Kit.Plain), m_Root.transform);
            first.Tilt.localRotation = Quaternion.Euler(10f, 0f, 0f);
            first.Reaction.localScale = Vector3.one * 2f;
            first.transform.localScale = Vector3.zero;

            pool.Release(first);
            pool.Release(first);
            Assert.IsNull(first.Entity);
            Assert.IsFalse(first.gameObject.activeSelf);
            Assert.AreEqual(0, pool.CountActive);

            var other = Place(m_Kit.Alpha);
            Assert.AreSame(first, pool.Get(other, m_Root.transform));
            Assert.AreSame(other, first.Entity);
            Assert.AreEqual(Quaternion.identity, first.Tilt.localRotation);
            Assert.AreEqual(Vector3.one, first.Reaction.localScale);
            Assert.AreEqual(Vector3.one, first.transform.localScale);
        }

        [Test]
        public void OwnPrefab_OwnPool()
        {
            var own = Object.Instantiate(m_Prefab);
            own.name = "Own";
            try
            {
                var model = Visual("Unique", new CardVisualSettings(null, null, null, null, own));
                var pool = CreatePool();
                var common = pool.Get(Place(m_Kit.Plain), m_Root.transform);
                pool.Release(common);
                var unique = pool.Get(Place(model), m_Root.transform);

                Assert.AreNotSame(common, unique);
            }
            finally
            {
                Object.DestroyImmediate(own.gameObject);
            }
        }

        [Test]
        public void LocationDisposed_ViewsUnbound()
        {
            var view = CreatePool().Get(Place(m_Kit.Plain), m_Root.transform);

            m_Scope.Dispose();

            Assert.IsNull(view.Entity);
        }

        [Test]
        public void ProjectConfig_HasPrefabAndBackground()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ContentRegistry>(ContentRegistryBuilder.RegistryPath);
            var config = registry.GetSingle<CardViewConfig>();

            Assert.IsTrue(config.Prefab.HasNodes);
            Assert.IsNotNull(config.DefaultBackground);
            Assert.IsNotNull(config.Prefab.WindowMaterial);
        }

        [Test]
        public void Dimmed_FaceAndTexts_ColorsReturn()
        {
            var view = CreatePool().Get(Place(m_Kit.Plain), m_Root.transform);
            var background = Layer(view, "Background");
            var stub = Text(view, "Stub");
            var backgroundColor = background.color;
            var stubColor = stub.color;

            view.SetDimmed(true);
            view.SetDimmed(true);
            var dimmed = background.color;
            Assert.Less(dimmed.grayscale, backgroundColor.grayscale);
            Assert.AreEqual(backgroundColor.a, dimmed.a);
            Assert.AreNotEqual(stubColor, stub.color);

            view.SetDimmed(false);
            Assert.AreEqual(backgroundColor, background.color);
            Assert.AreEqual(stubColor, stub.color);
        }

        private EntityModel Visual(string id, CardVisualSettings settings)
        {
            var model = m_Kit.Model(id, null);
            model.ComponentList.Add(settings);
            return model;
        }

        private CardViewPool CreatePool()
        {
            m_Cards = new CardSession(m_Kit);
            m_Root = new GameObject("Location").AddComponent<LocationRoot>();
            m_Scope = LocationScope.Create(m_Cards.Session, m_Kit.Location, m_Root.Initialize);
            return m_Scope.Get<CardViewPool>();
        }

        private Entity Place(EntityModel model)
        {
            return m_Cards.Place(model, "b2");
        }

        private static SpriteRenderer Layer(CardView view, string name)
        {
            return view.GetComponentsInChildren<SpriteRenderer>(includeInactive: true).Single(layer => layer.name == name);
        }

        private static TMP_Text Text(CardView view, string name)
        {
            return view.GetComponentsInChildren<TMP_Text>(includeInactive: true).Single(text => text.name == name);
        }
    }
}
