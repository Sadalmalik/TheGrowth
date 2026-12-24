namespace TheGrowth.EditorTools.Scripting
{
    // Вид сегмента строки; цвета - ScriptView.uss
    public enum ScriptSegmentKind
    {
        // Слова шаблона и значения без своего цвета
        Word,
        Keyword,
        Card,
        Slot,
        Number,
        Enum,
        Variable,

        // Ссылка на секцию (call, goto)
        Link,
        Tag,
        Comment,

        // Параметр не задан ([]): текст - имя параметра
        Unset,

        // Свойство без выражения, для которого это не ошибка
        AnySlot,

        // Значение, которое не записать в текст
        Unknown,

        // Исходный текст неразобранной строки
        Broken,
    }

    // Часть строки одного цвета: слова узла, значение параметра или имя параметра, выражение которого - блоком под строкой
    public sealed class ScriptSegment
    {
        public ScriptSegment(ScriptSegmentKind kind, string text, ScriptPlace place = null, bool isGlued = false)
        {
            Kind = kind;
            Text = text;
            Place = place;
            IsGlued = isGlued;
        }

        public ScriptSegmentKind Kind { get; }

        public string Text { get; }

        // Слитно после значения: единицы (2.25m), знак шаблона
        public string Suffix { get; internal set; } = string.Empty;

        // Что меняет клик: параметр или узел, которому принадлежат слова. null у слов команды, комментария и неразобранной строки
        public ScriptPlace Place { get; }

        // Без пробела перед сегментом
        public bool IsGlued { get; }

        public override string ToString()
        {
            return Text + Suffix;
        }
    }
}
