using System.Collections.Generic;
using System.Linq;
using TheGrowth.Core.Entities;
using TheGrowth.Presentation.Cards;
using UnityEngine;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Entities
{
    /// <summary>
    /// Место под превью карты в инспекторе модели: слои лица из <see cref="CardVisualSettings"/> спрайтами, в размерах и порядке
    /// вьюхи карты. Картинок нет - заглушка. Префаб вьюхи не рисуется.
    /// </summary>
    internal sealed class EntityPreview : VisualElement
    {
        // Внутри рамки
        private const float MaxWidth = 90f;
        private const float MaxHeight = 154f;

        private readonly VisualElement m_Layers = new VisualElement();
        private readonly Label m_Stub = new Label("No picture");
        private List<Sprite> m_Sprites;

        public int LayerCount => m_Layers.childCount;

        public EntityPreview()
        {
            AddToClassList("entity-preview");
            m_Layers.AddToClassList("entity-preview__layers");
            Add(m_Layers);
            m_Stub.AddToClassList("entity-preview__stub");
            Add(m_Stub);
        }

        public void Show(EntityModel model)
        {
            var sprites = GetSprites(model.FindSettings<CardVisualSettings>());
            if (m_Sprites != null && m_Sprites.SequenceEqual(sprites))
                return;

            m_Sprites = sprites;
            m_Layers.Clear();
            m_Stub.EnableInClassList("growth-hidden", sprites.Count > 0);
            EnableInClassList("entity-preview--empty", sprites.Count == 0);
            if (sprites.Count == 0)
                return;

            var card = sprites.Select(GetRect).Aggregate(Union);
            var scale = Mathf.Min(MaxWidth / card.width, MaxHeight / card.height);
            m_Layers.style.width = card.width * scale;
            m_Layers.style.height = card.height * scale;
            foreach (var sprite in sprites)
                m_Layers.Add(CreateLayer(sprite, card, scale));
        }

        // Снизу вверх
        private static List<Sprite> GetSprites(CardVisualSettings visual)
        {
            if (visual == null)
                return new List<Sprite>();

            var layers = visual.ShowPictureOverFrame
                ? new[] { visual.Background, visual.Frame, visual.Picture }
                : new[] { visual.Background, visual.Picture, visual.Frame };
            return layers.Where(sprite => sprite != null).ToList();
        }

        // Место спрайта относительно центра карты, ось Y вверх
        private static Rect GetRect(Sprite sprite)
        {
            return new Rect(-sprite.pivot / sprite.pixelsPerUnit, sprite.rect.size / sprite.pixelsPerUnit);
        }

        private static Rect Union(Rect a, Rect b)
        {
            return Rect.MinMaxRect(
                Mathf.Min(a.xMin, b.xMin),
                Mathf.Min(a.yMin, b.yMin),
                Mathf.Max(a.xMax, b.xMax),
                Mathf.Max(a.yMax, b.yMax));
        }

        private static Image CreateLayer(Sprite sprite, Rect card, float scale)
        {
            var rect = GetRect(sprite);
            return new Image
            {
                sprite = sprite,
                style =
                {
                    position = Position.Absolute,
                    left = (rect.xMin - card.xMin) * scale,
                    top = (card.yMax - rect.yMax) * scale,
                    width = rect.width * scale,
                    height = rect.height * scale,
                },
            };
        }
    }
}
