using UnityEngine;

namespace TheGrowth.EditorTools.Controls
{
    // Цвета чипа со своим фоном: текст, который на нем читается, и фон под курсором
    public static class ChipColorTool
    {
        private const float HoverAmount = 0.12f;

        // Черный или белый - у кого контраст с фоном выше (не ниже 4.5 на любом фоне)
        public static Color GetText(Color background)
        {
            return GetContrast(background, Color.white) >= GetContrast(background, Color.black)
                ? Color.white
                : Color.black;
        }

        // К цвету, противоположному тексту: контраст текста под курсором не падает
        public static Color GetHover(Color background)
        {
            var target = GetText(background) == Color.white ? Color.black : Color.white;
            return Color.Lerp(background, target, HoverAmount);
        }

        // Контраст по WCAG: от 1 (цвета равны) до 21
        public static float GetContrast(Color a, Color b)
        {
            var luminanceA = GetLuminance(a);
            var luminanceB = GetLuminance(b);
            return (Mathf.Max(luminanceA, luminanceB) + 0.05f) / (Mathf.Min(luminanceA, luminanceB) + 0.05f);
        }

        private static float GetLuminance(Color color)
        {
            var linear = color.linear;
            return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
        }
    }
}
