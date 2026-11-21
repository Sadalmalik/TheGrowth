using TheGrowth.UI.Root;

namespace TheGrowth.UI.Loading
{
    // Экран загрузки - окно слоя UILayer.Loading, поверх всех. Ввод на время перехода блокирует GameFlow
    public sealed class LoadingViewModel : WindowViewModel
    {
        public override bool IsModal
            => false;

        public override bool Cancel()
        {
            return false;
        }
    }
}
