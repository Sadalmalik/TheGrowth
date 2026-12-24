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

        // Сколько секунд ждать инспектор, который переимпорт создает заново
        private const float FocusTimeout = 2f;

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

        // Секция: по умолчанию свернута, если есть заголовок
        public bool IsExpanded(ScriptSectionBlock section)
        {
            return SessionState.GetBool(GetFoldKey(section.Key), section.Title == null);
        }

        public void SetExpanded(ScriptSectionBlock section, bool isExpanded)
        {
            SessionState.SetBool(GetFoldKey(section.Key), isExpanded);
        }

        /// <summary>
        /// Перенести свернутость на дерево после правки: ключи меняются вместе с заголовками и порядком блоков. Блоки
        /// сопоставляются по строке исходного файла (<see cref="Command.Location"/>); новые - свернуты, если есть заголовок.
        /// </summary>
        internal void MoveFolds(ScriptDocument from, ScriptDocument to)
        {
            var sections = from.Sections.ToDictionary(section => section.Key, IsExpanded);
            var blocks = from.GetBlocks()
                .Where(block => block.Command is { Location: { IsValid: true } })
                .ToDictionary(block => block.Command.Location.Line, block => block.FoldKey == null || IsExpanded(block));
            foreach (var section in to.Sections)
            {
                if (sections.TryGetValue(section.Key, out bool isExpanded))
                    SetExpanded(section, isExpanded);
            }

            foreach (var block in to.GetBlocks().Where(block => block.FoldKey != null).ToList())
            {
                blocks.TryGetValue(block.Command.Location.Line, out bool isExpanded);
                SetExpanded(block, isExpanded);
            }
        }

        // Клавиши работали в редакторе, который сейчас исчезнет: их получит новый
        public void RequestFocus()
        {
            SessionState.SetFloat(GetKey("focus"), (float)EditorApplication.timeSinceStartup);
        }

        // true - один раз после RequestFocus
        public bool TakeFocus()
        {
            var time = SessionState.GetFloat(GetKey("focus"), float.MinValue);
            SessionState.EraseFloat(GetKey("focus"));
            return (float)EditorApplication.timeSinceStartup - time < FocusTimeout;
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
