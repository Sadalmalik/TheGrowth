using UnityEngine;

namespace TheGrowth.Core.Scripting
{
    [Script("log", "log [Message]")]
    [ScriptInfo(ScriptCategory.Game, "Пишет сообщение в консоль Unity. Для отладки: игрок его не видит.")]
    public sealed class DebugLog : InstantCommand
    {
        public string Message;

        public override bool IsPresentation => true;

        protected override void Run(ScriptContext context)
        {
            Debug.Log(Message);
        }
    }
}
