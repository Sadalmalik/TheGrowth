using Cysharp.Threading.Tasks;

namespace TheGrowth.Core.Scripting
{
    // Команда скрипта. Асинхронна: следующая команда выполняется после завершения текущей
    public abstract class Command : ScriptNode
    {
        /// <summary>
        /// Место команды в исходном тексте. Выставляет парсер; используется в сообщениях об ошибках.
        /// Свойство, а не поле: в данные команды не входит.
        /// </summary>
        public ScriptLocation Location { get; set; }

        /// <summary>
        /// ID строки (<c>#k3f9a2</c> в конце первой строки команды): ключ локализации и проверка позиции
        /// при загрузке сохранения. null - ID нет. Выставляет парсер, печатает принтер.
        /// </summary>
        public string LineId { get; set; }

        // Заголовок блока (/// текст прямо над командой); null - заголовка нет. У комментария не бывает
        public string Title { get; set; }

        // Первый незаданный параметр ([]) в выражениях команды, без вложенных команд; null - нет. Обновляется только при разборе
        public string UnsetParamError { get; set; }

        /// <summary>
        /// Команда показа: не меняет состояние игры, поэтому <c>background</c> только из таких команд не держит ввод карт и
        /// точку сохранения (<see cref="ScriptExecution.IsPresentation"/>).
        /// </summary>
        public virtual bool IsPresentation => false;

        public abstract UniTask Execute(ScriptContext context);
    }
}
