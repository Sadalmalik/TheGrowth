using System;
using System.Linq;
using UnityEditor;

namespace TheGrowth.EditorTools.Scripting
{
    /// <summary>
    /// Свёрнутость и выбор в редакторе скрипта: в <see cref="SessionState"/> до закрытия Unity, по ID файла - общие для всех
    /// инспекторов файла. Номеров строк в ключах нет: файл меняют и снаружи.
    /// </summary>
    public sealed class ScriptViewState
    {
        private const char Separator = '\n';

        private readonly string m_Prefix;

        public ScriptViewState(string fileId)
        {
            m_Prefix = $"TheGrowth.Script/{fileId}/";
        }

        // Секция, к которой прокрутить редактор файла при открытии; null - нет
        public string TargetSection
        {
            get
            {
                var name = SessionState.GetString(GetKey("target"), string.Empty);
                return name.Length > 0 ? name : null;
            }
            set => SessionState.SetString(GetKey("target"), value ?? string.Empty);
        }

        public string GetFoldKey(string key)
        {
            return GetKey($"fold/{key}");
        }

        // Блок с заголовком: по умолчанию свернут
        public bool IsExpanded(ScriptBlock block)
        {
            return SessionState.GetBool(GetFoldKey(block.FoldKey), defaultValue: false);
        }

        public void SetExpanded(ScriptBlock block, bool isExpanded)
        {
            SessionState.SetBool(GetFoldKey(block.FoldKey), isExpanded);
        }

        public void SaveSelection(ScriptBlock block)
        {
            var value = block != null ? string.Join(Separator, block.Path, block.Text) : string.Empty;
            SessionState.SetString(GetKey("selection"), value);
        }

        /// <summary>
        /// Выбранный блок в новом дереве файла: на том же месте с тем же текстом; иначе ближайший с тем же текстом (выше добавили
        /// или убрали строки); иначе на том же месте (изменили сам блок). null - не найден.
        /// </summary>
        public ScriptBlock FindSelection(ScriptDocument document)
        {
            var parts = SessionState.GetString(GetKey("selection"), string.Empty).Split(Separator, 2);
            if (parts.Length < 2)
                return null;

            var path = parts[0];
            var text = parts[1];
            var blocks = document.GetBlocks().ToList();
            var index = blocks.FindIndex(block => block.Path == path);
            if (index >= 0 && blocks[index].Text == text)
                return blocks[index];

            // Места больше нет: блок был в конце списка, ищем от конца секции
            var sectionKey = path.Split('/')[0];
            var origin = index >= 0 ? index : blocks.FindLastIndex(block => block.Section.Key == sectionKey);
            var nearest = blocks
                .Where(block => block.Text == text && block.Section.Key == sectionKey)
                .OrderBy(block => Math.Abs(blocks.IndexOf(block) - origin))
                .FirstOrDefault();
            return nearest ?? (index >= 0 ? blocks[index] : null);
        }

        private string GetKey(string name)
        {
            return m_Prefix + name;
        }
    }
}
