namespace TheGrowth.Core.Scripting.Text
{
    public enum TokenKind
    {
        // Слово: ключевое слово шаблона, ID конфига, имя секции, значение enum, true / false
        Identifier,

        // Число без знака: 12, 0.5. Минус - отдельный токен -
        Number,

        // Строка в кавычках; Token.Text - значение после разбора экранирования
        String,

        // $имя; Token.Text - имя без $
        Variable,

        // Знак или составной оператор (&gt;=, ==, ...)
        Punctuation,

        /// <summary>Ошибка лексики; <see cref="Token.Text"/> - сообщение. Ошибкой разбора становится, только если токен не попал в текст до конца строки.</summary>
        Error,
    }

    // Токен строки. Позиции - индексы в разбираемой строке
    public readonly struct Token
    {
        public TokenKind Kind { get; }

        public string Text { get; }

        public int Start { get; }

        public int Length { get; }

        public int End
            => Start + Length;

        public Token(TokenKind kind, string text, int start, int length)
        {
            Kind = kind;
            Text = text;
            Start = start;
            Length = length;
        }

        public bool Is(TokenKind kind, string text)
        {
            return Kind == kind && Text == text;
        }

        public bool IsPunctuation(string text)
        {
            return Kind == TokenKind.Punctuation && Text == text;
        }

        public bool SameAs(Token other)
        {
            return Kind == other.Kind && Text == other.Text;
        }

        public override string ToString()
        {
            return $"{Kind} '{Text}' at {Start}";
        }
    }
}
