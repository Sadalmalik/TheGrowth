using System;
using System.IO;
using System.Text;
using System.Threading;
using UnityEditor;

namespace TheGrowth.EditorTools.Scripting
{
    // Чтение и запись файла скрипта: UTF-8 без BOM; запись - целиком или никак
    internal static class ScriptFileTool
    {
        public const string ChangedOutside =
            "The file was changed outside of the inspector: nothing is written, check the script and repeat the edit.";

        private const string TempFolder = "Temp";

        // Файл на мгновение держат антивирус, индексатор или сохраняющий его редактор: ждать до половины секунды
        private const int AttemptCount = 11;
        private const int AttemptDelay = 50;

        /// <summary>
        /// Текст файла. Файла нет, он занят или не в UTF-8 - null и причина в <paramref name="error"/>: замена неизвестных байтов
        /// при записи испортила бы его.
        /// </summary>
        /// <param name="isBusy">Файл есть, но не прочитан: позже может получиться.</param>
        public static string Read(string path, out string error, out bool isBusy)
        {
            error = null;
            isBusy = false;
            if (!File.Exists(path))
            {
                error = $"File not found: {path}";
                return null;
            }

            try
            {
                byte[] bytes = null;
                Retry(() => bytes = File.ReadAllBytes(path));
                var start = HasBom(bytes) ? 3 : 0;
                var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
                return encoding.GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                error = $"{path} is not a UTF-8 file: save it as UTF-8 in an external editor.";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                isBusy = File.Exists(path);
                error = $"The file cannot be read: {exception.Message}";
            }

            return null;
        }

        private static bool HasBom(byte[] bytes)
        {
            return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        }

        // Проверка без ожидания: файл сейчас не прочитать
        public static bool IsLocked(string path)
        {
            if (!File.Exists(path))
                return false;

            try
            {
                using (File.OpenRead(path))
                    return false;
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Записать и переимпортировать; null - записано. Текст пишется рядом с проектом и подменяет файл: прерванная запись не
        /// оставит половину скрипта.
        /// </summary>
        /// <param name="expected">Текст, который правка заменяет: на диске другой - файл не трогается.</param>
        public static string Write(string path, string expected, string text)
        {
            if (expected == null)
                throw new ArgumentNullException(nameof(expected));

            if (text == null)
                throw new ArgumentNullException(nameof(text));

            var temp = $"{TempFolder}/{Guid.NewGuid():N}.script-write";
            try
            {
                Directory.CreateDirectory(TempFolder);
                File.WriteAllText(temp, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                var isReplaced = false;
                Retry(() => isReplaced = TryReplace(temp, path, expected));
                if (!isReplaced)
                {
                    Delete(temp);
                    return ChangedOutside;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Старого файла нет: новый текст остался только во временном
                if (!File.Exists(path))
                    return $"The file cannot be written, its new text is in {temp}: {exception.Message}";

                Delete(temp);
                return $"The file cannot be written: {exception.Message}";
            }

            // Файл тестов лежит вне проекта
            if (AssetImporter.GetAtPath(path) != null)
                AssetDatabase.ImportAsset(path);

            return null;
        }

        // false - на диске не expected. Сверка - при каждой попытке: пока файл был занят, в него могли сохранить другой текст.
        // Прерванная подмена может убрать старый файл, не поставив новый: тогда новый ставится на его место
        private static bool TryReplace(string temp, string path, string expected)
        {
            if (!File.Exists(path))
            {
                File.Move(temp, path);
                return true;
            }

            var bytes = File.ReadAllBytes(path);
            var start = HasBom(bytes) ? 3 : 0;
            if (!bytes.AsSpan(start).SequenceEqual(Encoding.UTF8.GetBytes(expected)))
                return false;

            File.Replace(temp, path, destinationBackupFileName: null);
            return true;
        }

        // Временный файл тоже могут держать; Unity очищает Temp при выходе
        private static void Delete(string temp)
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }

        private static void Retry(Action action)
        {
            for (var i = 1;; i++)
            {
                try
                {
                    action();
                    return;
                }
                catch (IOException exception) when (i < AttemptCount && exception is not FileNotFoundException)
                {
                    Thread.Sleep(AttemptDelay);
                }
            }
        }
    }
}
