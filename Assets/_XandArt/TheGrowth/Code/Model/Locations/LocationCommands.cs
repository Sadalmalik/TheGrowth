using TheGrowth.Core.Scripting;

namespace TheGrowth.Model.Locations
{
    [Script("open_location", "open location [Model]")]
    [ScriptInfo(
        ScriptCategory.Game,
        "Открывает локацию для экспедиции: она появится на экране старта последней. Если уже открыта, ничего не меняет.")]
    public sealed class OpenLocationCommand : InstantCommand
    {
        [ExpeditionLocation]
        public LocationModel Model;

        protected override void Run(ScriptContext context)
        {
            context.Get<OpenLocationsSystem>().Open(Model);
        }
    }

    [Script("close_location", "close location [Model]")]
    [ScriptInfo(
        ScriptCategory.Game,
        "Закрывает локацию для экспедиции: на экране старта её больше не будет. Если не открыта, ничего не меняет.")]
    public sealed class CloseLocationCommand : InstantCommand
    {
        [ExpeditionLocation]
        public LocationModel Model;

        protected override void Run(ScriptContext context)
        {
            context.Get<OpenLocationsSystem>().Close(Model);
        }
    }
}
