using NUnit.Framework;
using TheGrowth.Presentation.Cards;
using UnityEngine;

namespace TheGrowth.Tests.EditMode.Presentation
{
    // Выбор следующей карты стиком: рука веером внизу экрана и герой над ней
    public sealed class CardGamepadTests
    {
        private static readonly Vector2[] s_Points =
        {
            new Vector2(700f, 150f),
            new Vector2(800f, 160f),
            new Vector2(900f, 150f),
            new Vector2(750f, 600f)
        };

        [TestCase(0, 1f, 0f, 1)]
        [TestCase(1, 1f, 0f, 2)]
        [TestCase(2, -1f, 0f, 1)]
        [TestCase(0, 0f, 1f, 3)]
        [TestCase(2, 0f, 1f, 3)]
        [TestCase(3, 0f, -1f, 1)]
        [TestCase(2, 1f, 0f, -1)]
        [TestCase(0, 0f, -1f, -1)]
        public void FindNext(int from, float x, float y, int expected)
        {
            Assert.AreEqual(expected, CardGamepad.FindNext(s_Points, s_Points[from], new Vector2(x, y)));
        }
    }
}
