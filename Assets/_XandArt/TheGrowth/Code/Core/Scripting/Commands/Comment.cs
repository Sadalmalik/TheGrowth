namespace TheGrowth.Core.Scripting
{
    /// <summary>
    /// Комментарий <c>// ...</c>: пустая команда в дереве, чтобы комментарий пережил пересохранение.
    /// Шаблона нет: строку-комментарий распознаёт парсер, печатает принтер.
    /// </summary>
    public sealed class Comment : InstantCommand
    {
        // Текст после // как есть (с ведущим пробелом, если он был)
        public string Text;

        public override bool IsPresentation => true;

        protected override void Run(ScriptContext context)
        {
        }
    }
}
