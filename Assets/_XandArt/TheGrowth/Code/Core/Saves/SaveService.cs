using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using TheGrowth.Architecture.IOC;
using UnityEngine;

namespace TheGrowth.Core.Saves
{
    /// <summary>
    /// Слоты сохранений (глобальная область): список, сохранить, загрузить, удалить - через <see cref="ISaveStorage"/>.
    /// Ручные слоты без лимита (ID - по времени записи), автосейвы - <see cref="AutosaveSlotCount"/> слота по кругу:
    /// перезаписывается самый старый по дате в meta, пустой или повреждённый - первым. Операции выполняются по одной в
    /// порядке вызова (запись автосейва не пересекается с записью другого слота и чтением списка). Когда сохранять,
    /// решает <c>GameFlow</c> (точки сохранения); сервис только пишет и читает.
    /// </summary>
    public sealed class SaveService : SharedObject
    {
        public const int AutosaveSlotCount = 3;
        public const string AutosavePrefix = "auto_";
        public const string ManualPrefix = "manual_";

        private static readonly Regex SlotIdPattern = new Regex("^[a-z0-9_-]+$", RegexOptions.CultureInvariant);

#pragma warning disable CS0649 // заполняется контейнером через [Inject]
        [Inject]
        private ISaveStorage m_Storage;
#pragma warning restore CS0649

        private readonly Func<DateTime> m_UtcNow;
        private readonly Queue<UniTaskCompletionSource> m_Waiting = new Queue<UniTaskCompletionSource>();
        private bool m_IsBusy;

        /// <param name="utcNow">Часы для даты записи (тесты); по умолчанию <see cref="DateTime.UtcNow"/>.</param>
        public SaveService(Func<DateTime> utcNow = null)
        {
            m_UtcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        // ID слота - имя файла: латиница в нижнем регистре, цифры, "_", "-"
        public static bool IsValidSlotId(string slotId)
        {
            return slotId != null && SlotIdPattern.IsMatch(slotId);
        }

        // ID автосейва по номеру от 0: auto_1, auto_2, 
        public static string GetAutosaveSlotId(int index)
        {
            return AutosavePrefix + (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        // Слоты по дате записи, новые первыми; поврежденные - в конце. У каждого слота читается только meta.json
        public async UniTask<IReadOnlyList<SaveSlotInfo>> ListAsync(CancellationToken token = default)
        {
            using (await LockAsync())
            {
                var ids = await m_Storage.ListAsync(token);
                var slots = new List<SaveSlotInfo>(ids.Count);
                foreach (var id in ids)
                {
                    if (!IsValidSlotId(id))
                        continue;

                    var slot = await ReadInfoAsync(id, token);
                    if (slot != null)
                        slots.Add(slot);
                }

                slots.Sort(CompareByDate);
                return slots;
            }
        }

        /// <summary>
        /// Записать сейв. <see cref="SaveSlotKind.Manual"/>: <paramref name="slotId"/> null - новый слот, иначе перезапись
        /// ручного слота. <see cref="SaveSlotKind.Auto"/>: слот выбирается по кругу, <paramref name="slotId"/> не задаётся.
        /// В meta ставятся дата записи и вид слота. Ошибка записи пробрасывается и не портит прежний файл слота.
        /// </summary>
        public async UniTask<SaveSlotInfo> SaveAsync(
            SaveGame save,
            SaveSlotKind kind,
            string slotId = null,
            CancellationToken token = default)
        {
            if (save == null)
                throw new ArgumentNullException(nameof(save));

            if (kind == SaveSlotKind.Auto && slotId != null)
                throw new ArgumentException("Autosave slot is chosen by rotation", nameof(slotId));

            if (slotId != null
                && (!IsValidSlotId(slotId) || slotId.StartsWith(AutosavePrefix, StringComparison.Ordinal)))
                throw new ArgumentException($"Invalid manual slot id '{slotId}'", nameof(slotId));

            using (await LockAsync())
            {
                var now = m_UtcNow();
                var id = slotId;
                if (id == null)
                    id = kind == SaveSlotKind.Auto
                        ? await ChooseAutosaveSlotAsync(token)
                        : await CreateManualSlotIdAsync(now, token);

                save.Meta.SavedAtUtc = now;
                save.Meta.Kind = kind;
                await m_Storage.WriteAsync(id, stream => SaveArchive.Write(save, stream), token);
                return new SaveSlotInfo(id, save.Meta);
            }
        }

        // Прочитать и проверить слот целиком (описание, все секции). Нет слота или он поврежден - SaveException
        public async UniTask<SaveGame> LoadAsync(string slotId, CancellationToken token = default)
        {
            if (!IsValidSlotId(slotId))
                throw new SaveException(SaveErrorKind.NotFound, $"Invalid slot id '{slotId}'");

            using (await LockAsync())
            {
                Stream stream;
                try
                {
                    stream = await m_Storage.OpenReadAsync(slotId, token);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    throw new SaveException(
                        SaveErrorKind.Corrupted,
                        $"Slot '{slotId}' can't be opened: {exception.Message}",
                        exception);
                }

                if (stream == null)
                    throw new SaveException(SaveErrorKind.NotFound, $"Slot '{slotId}' not found");

                using (stream)
                {
                    try
                    {
                        return SaveArchive.Read(stream);
                    }
                    catch (SaveException exception)
                    {
                        throw new SaveException(exception.Kind, $"Slot '{slotId}': {exception.Message}", exception);
                    }
                }
            }
        }

        /// <summary>
        /// Превью слота (PNG) для списка слотов: читается только запись превью. Превью нет, слота нет или он повреждён -
        /// null (повреждённый - предупреждение в лог).
        /// </summary>
        public async UniTask<byte[]> LoadThumbnailAsync(string slotId, CancellationToken token = default)
        {
            if (!IsValidSlotId(slotId))
                return null;

            using (await LockAsync())
            {
                try
                {
                    using (var stream = await m_Storage.OpenReadAsync(slotId, token))
                        return stream == null ? null : SaveArchive.ReadThumbnail(stream);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    Debug.LogWarning($"[Saves] Thumbnail of slot '{slotId}' can't be read: {exception.Message}");
                    return null;
                }
            }
        }

        public async UniTask DeleteAsync(string slotId, CancellationToken token = default)
        {
            if (!IsValidSlotId(slotId))
                throw new ArgumentException($"Invalid slot id '{slotId}'", nameof(slotId));

            using (await LockAsync())
                await m_Storage.DeleteAsync(slotId, token);
        }

        // Дождаться конца начатых операций (выход из приложения после записи)
        public async UniTask WaitIdleAsync()
        {
            var turn = await LockAsync();
            turn.Dispose();
        }

#region Slots

        // Описание слота; слота нет - null; не читается - поврежденный слот (предупреждение в лог)
        private async UniTask<SaveSlotInfo> ReadInfoAsync(string slotId, CancellationToken token)
        {
            try
            {
                using (var stream = await m_Storage.OpenReadAsync(slotId, token))
                    return stream == null ? null : new SaveSlotInfo(slotId, SaveArchive.ReadMeta(stream));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Debug.LogWarning($"[Saves] Slot '{slotId}' is broken: {exception.Message}");
                return new SaveSlotInfo(slotId, null, exception.Message);
            }
        }

        // Пустой или поврежденный автосейв - первым (по номеру), иначе самый старый по дате в meta
        private async UniTask<string> ChooseAutosaveSlotAsync(CancellationToken token)
        {
            string oldest = null;
            var oldestDate = DateTime.MaxValue;
            for (var i = 0; i < AutosaveSlotCount; i++)
            {
                var id = GetAutosaveSlotId(i);
                var slot = await ReadInfoAsync(id, token);
                if (slot is not { IsBroken: false })
                    return id;

                if (slot.Meta.SavedAtUtc >= oldestDate)
                    continue;

                oldestDate = slot.Meta.SavedAtUtc;
                oldest = id;
            }

            return oldest;
        }

        private async UniTask<string> CreateManualSlotIdAsync(DateTime now, CancellationToken token)
        {
            var ids = new HashSet<string>(await m_Storage.ListAsync(token), StringComparer.Ordinal);
            var baseId = ManualPrefix + now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            var id = baseId;
            for (var n = 2; ids.Contains(id); n++)
                id = baseId + "_" + n.ToString(CultureInfo.InvariantCulture);

            return id;
        }

        private static int CompareByDate(SaveSlotInfo a, SaveSlotInfo b)
        {
            if (a.IsBroken != b.IsBroken)
                return a.IsBroken ? 1 : -1;

            var byDate = a.IsBroken ? 0 : b.Meta.SavedAtUtc.CompareTo(a.Meta.SavedAtUtc);
            return byDate != 0 ? byDate : string.CompareOrdinal(a.SlotId, b.SlotId);
        }

#endregion


#region Queue

        /// <summary>
        /// Очередь операций (главный поток): операция начинается после <c>Dispose</c> результата предыдущей. Ожидание
        /// очереди не отменяется: брошенная очередь заблокировала бы следующие операции.
        /// </summary>
        private async UniTask<IDisposable> LockAsync()
        {
            if (m_IsBusy)
            {
                var turn = new UniTaskCompletionSource();
                m_Waiting.Enqueue(turn);
                await turn.Task;
            }

            m_IsBusy = true;
            return new Turn(this);
        }

        private void Release()
        {
            if (m_Waiting.Count > 0)
                m_Waiting.Dequeue().TrySetResult();
            else
                m_IsBusy = false;
        }

        private sealed class Turn : IDisposable
        {
            private SaveService m_Service;

            public Turn(SaveService service)
            {
                m_Service = service;
            }

            public void Dispose()
            {
                m_Service?.Release();
                m_Service = null;
            }
        }

#endregion
    }
}
