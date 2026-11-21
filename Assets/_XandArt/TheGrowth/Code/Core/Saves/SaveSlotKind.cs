namespace TheGrowth.Core.Saves
{
    // Вид слота: ручное сохранение (без лимита) или автосейв (SaveService.AutosaveSlotCount по кругу)
    public enum SaveSlotKind
    {
        Manual = 0,
        Auto = 1,
    }
}
