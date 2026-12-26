using System;

namespace TheGrowth.Core.Saves
{
    /// <summary>
    /// Описание слота (<c>meta.json</c>): по нему строится список слотов без чтения секций. Время записи и вид слота
    /// ставит <see cref="SaveService"/>, версию формата - <see cref="SaveArchive"/>; версию игры, время в игре, шаг
    /// сюжета и локацию - тот, кто сохраняет (<c>GameFlow</c>). Имена полей - ключи JSON (camelCase).
    /// </summary>
    public sealed class SaveMeta
    {
        // Версия формата архива (SaveArchive.FormatVersion), не версия секций
        public int FormatVersion;

        // Версия игры (Application.version), записавшей слот
        public string GameVersion;

        // Время записи, UTC
        public DateTime SavedAtUtc;

        // Время в игре, секунды
        public double PlayTimeSeconds;

        // Название шага сюжета; пусто, пока нет StorySystem
        public string StoryStep;

        // ID локации, в которой сделано сохранение
        public string Location;

        public SaveSlotKind Kind;
    }
}
