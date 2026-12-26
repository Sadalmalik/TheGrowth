using TheGrowth.Architecture.IOC;
using UnityEngine;

namespace TheGrowth.Presentation.Locations
{
    /// <summary>
    /// Точка на экране, которой управляет геймпад (область локации): выбранная или взятая карта. Есть, пока последним
    /// использован геймпад; null - действует указатель (мышь, касание).
    /// </summary>
    public sealed class GamepadCursor : SharedObject
    {
        public Vector2? Position { get; private set; }

        // Камера движется за точкой у края экрана; во время хода и без выбранной карты - нет
        public bool IsFollowed { get; set; }

        public void MoveTo(Vector2 position)
        {
            Position = new Vector2(
                Mathf.Clamp(position.x, 0f, Screen.width),
                Mathf.Clamp(position.y, 0f, Screen.height));
        }

        public void Clear()
        {
            Position = null;
            IsFollowed = false;
        }
    }
}
