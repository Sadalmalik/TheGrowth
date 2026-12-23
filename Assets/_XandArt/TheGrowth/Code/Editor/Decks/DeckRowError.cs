namespace TheGrowth.EditorTools.Decks
{
    public enum DeckRowField
    {
        Model,
        Count,
    }

    // Ошибка строки колоды: индекс строки, поле, причина
    public readonly struct DeckRowError
    {
        private readonly string m_ModelId;

        public int Row { get; }

        public DeckRowField Field { get; }

        public string Message { get; }

        /// <param name="modelId">Конфиг строки; null - не задан.</param>
        public DeckRowError(int row, DeckRowField field, string message, string modelId = null)
        {
            Row = row;
            Field = field;
            Message = message;
            m_ModelId = modelId;
        }

        // Для сообщения вне строки (проверка контента): с индексом и конфигом
        public override string ToString()
        {
            return m_ModelId == null ? $"row {Row}: {Message}" : $"row {Row} ('{m_ModelId}'): {Message}";
        }
    }
}
