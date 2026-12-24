using System.Linq;
using TheGrowth.Core.Scripting;
using TheGrowth.Core.Variables;
using UnityEngine.UIElements;

namespace TheGrowth.EditorTools.Scripting
{
    // Шаблон узла или переменная в списке выбора: без скобок, параметры - именем и цветом типа, как в строке скрипта
    public sealed class ScriptTemplateLabel : VisualElement
    {
        public ScriptTemplateLabel(ScriptTemplate template)
        {
            Init();

            // У операторов операнды - строками, в списке - только слово
            if (ScriptOperatorTool.GetKind(template) != ScriptOperatorKind.None)
            {
                AddPart(ScriptSegmentKind.Word, GetText(template), isGlued: false);
                return;
            }

            // Единица слитно с именем параметра не читается: size m, а не sizem
            foreach (var part in template.Header.Parts)
            {
                if (part.Param != null)
                    AddPart(ScriptValueTool.GetKind(part.Param.Value), ScriptValueTool.GetName(part.Param), isGlued: false);
                else if (!string.IsNullOrWhiteSpace(part.Text))
                    AddPart(ScriptSegmentKind.Word, part.Text.Trim(), isGlued: false);
            }
        }

        public ScriptTemplateLabel(VariableDeclaration declaration)
        {
            Init();
            bool isCard = declaration.Scope == VariableScope.Card;
            if (isCard)
                AddPart(ScriptSegmentKind.Card, "card", isGlued: false);

            var name = isCard ? $".{declaration.Name}" : $"${declaration.Name}";
            AddPart(ScriptSegmentKind.Variable, name, isGlued: isCard);
        }

        private void Init()
        {
            ScriptView.AddStyles(this);
            AddToClassList("script-template");
        }

        // Текст пункта для поиска
        public static string GetText(ScriptTemplate template)
        {
            if (ScriptOperatorTool.GetKind(template) != ScriptOperatorKind.None)
                return template.Header.Elements[1].Literal.Text;

            var parts = template.Header.Parts.Select(part => part.Text?.Trim() ?? ScriptValueTool.GetName(part.Param));
            return string.Join(" ", parts.Where(text => text.Length > 0));
        }

        private void AddPart(ScriptSegmentKind kind, string text, bool isGlued)
        {
            // Чип - вид самого тега, а не имени параметра
            bool isTag = kind == ScriptSegmentKind.Tag;
            var segment = new ScriptSegment(isTag ? ScriptSegmentKind.Word : kind, text, isGlued: isGlued);
            var view = new ScriptSegmentView(segment, tags: null);
            view.EnableInClassList("script-template__tag", isTag);
            Add(view);
        }
    }
}
