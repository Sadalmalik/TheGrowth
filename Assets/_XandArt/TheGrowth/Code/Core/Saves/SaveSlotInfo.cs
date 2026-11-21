namespace TheGrowth.Core.Saves
{
    // Строка списка слотов: ID и описание (meta.json). Описание не читается - слот поврежден
    public sealed class SaveSlotInfo
    {
        public SaveSlotInfo(string slotId, SaveMeta meta, string error = null)
        {
            SlotId = slotId;
            Meta = meta;
            Error = error;
        }

        public string SlotId { get; }

        // Описание слота; null - слот поврежден (Error)
        public SaveMeta Meta { get; }

        public string Error { get; }

        public bool IsBroken
            => Meta == null;

        public override string ToString()
        {
            return IsBroken
                ? $"{SlotId} (broken: {Error})"
                : $"{SlotId} ({Meta.Kind}, {Meta.SavedAtUtc:u}, {Meta.Location})";
        }
    }
}
