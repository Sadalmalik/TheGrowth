using System;
using TheGrowth.Core.Entities;
using UnityEngine;

namespace TheGrowth.Model.Entities
{
    // Настройки мозга карты - обязательного компонента вида "карта" (RequiredComponents)
    [Serializable]
    [ComponentKey("card_brain")]
    public sealed class CardBrainSettings : ComponentSettings<CardBrain>
    {
        [SerializeField]
        [Tooltip("The card is face up when created. A slot may turn it when the card is placed there.")]
        private bool m_FaceUp = true;

        // Лицом вверх при создании
        public bool FaceUp
            => m_FaceUp;
    }

    /// <summary>
    /// Мозг карты - обязательный компонент карты, состояние карты в игре. Пока - лицом вверх или рубашкой; хуки и свойства
    /// скриптов карты - следующий шаг E03. Состояние в сейве - <see cref="CardBrainSave"/> под ключом <c>card_brain</c>.
    /// </summary>
    public sealed class CardBrain : ComponentBehaviour<CardBrainSettings, CardBrainSave>
    {
        public bool IsFaceUp { get; private set; }

        // При перемещении и создании в слоте - до SlotSystem.Moved и EntityRegistry.Created; при загрузке события нет
        public event Action<CardBrain> FaceChanged;

        // Повернуть лицом вверх или рубашкой; true - состояние изменилось
        public bool SetFaceUp(bool faceUp)
        {
            if (IsFaceUp == faceUp)
                return false;

            IsFaceUp = faceUp;
            FaceChanged?.Invoke(this);
            return true;
        }

        protected override void OnCreated()
        {
            IsFaceUp = Settings.FaceUp;
        }

        protected override CardBrainSave WriteState()
        {
            return new CardBrainSave { FaceUp = IsFaceUp };
        }

        protected override void ReadState(CardBrainSave state)
        {
            IsFaceUp = state.FaceUp;
        }
    }

    // DTO состояния CardBrain. Имена полей - ключи JSON: переименование поля - миграция
    public sealed class CardBrainSave
    {
        public bool FaceUp;
    }
}
