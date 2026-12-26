using R3;
using TheGrowth.Architecture.IOC;
using TheGrowth.Architecture.MVVM;
using TheGrowth.UI.Cards;
using TheGrowth.UI.Expeditions;
using TheGrowth.UI.Hub;
using TheGrowth.UI.Loading;
using TheGrowth.UI.MainMenu;
using TheGrowth.UI.Pause;
using TheGrowth.UI.Popups;
using TheGrowth.UI.Saves;

namespace TheGrowth.UI.Root
{
    /// <summary>
    /// Корневая VM UI (глобальная область): свойство на слой (<see cref="UILayer"/>), окно слоя существует, пока
    /// свойство не null. Открыть окно - <c>Layer.Open(vm)</c>, закрыть - <c>Layer.Close()</c> или <c>vm.Close()</c>
    /// (<see cref="ViewModelPropertyExtensions"/>). Кто подписан на свойства - <see cref="UIManager"/> (явный список,
    /// без рефлексии).
    /// </summary>
    public sealed class UIRootViewModel : ViewModel, IShared
    {
        public ReactiveProperty<ExpeditionViewModel> Expedition { get; } = new ReactiveProperty<ExpeditionViewModel>();

        public ReactiveProperty<HubViewModel> Hub { get; } = new ReactiveProperty<HubViewModel>();

        public ReactiveProperty<CardInspectViewModel> CardInspect { get; } = new ReactiveProperty<CardInspectViewModel>();

        public ReactiveProperty<ExpeditionResultViewModel> ExpeditionResult { get; } =
            new ReactiveProperty<ExpeditionResultViewModel>();

        public ReactiveProperty<MainMenuViewModel> MainMenu { get; } = new ReactiveProperty<MainMenuViewModel>();

        public ReactiveProperty<PauseViewModel> Pause { get; } = new ReactiveProperty<PauseViewModel>();

        public ReactiveProperty<SaveLoadViewModel> SaveLoad { get; } = new ReactiveProperty<SaveLoadViewModel>();

        public ReactiveProperty<PopupViewModel> Popup { get; } = new ReactiveProperty<PopupViewModel>();

        public ReactiveProperty<LoadingViewModel> Loading { get; } = new ReactiveProperty<LoadingViewModel>();

        void IShared.Init()
        {
        }

        // Окна закрываются сверху вниз, затем свойства завершаются
        protected override void OnDispose()
        {
            Loading.Close();
            Popup.Close();
            SaveLoad.Close();
            Pause.Close();
            MainMenu.Close();
            ExpeditionResult.Close();
            CardInspect.Close();
            Hub.Close();
            Expedition.Close();

            Loading.Dispose();
            Popup.Dispose();
            SaveLoad.Dispose();
            Pause.Dispose();
            MainMenu.Dispose();
            ExpeditionResult.Dispose();
            CardInspect.Dispose();
            Hub.Dispose();
            Expedition.Dispose();
        }
    }
}
