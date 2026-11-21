using TheGrowth.Architecture.MVVM;

namespace TheGrowth.Tests.Support
{
    // Вьюха данных (не VM) для списка виджетов
    public sealed class TestItemView : View<TestItem>
    {
        public int BindCount { get; private set; }

        protected override void OnBind()
        {
            BindCount++;
        }
    }
}
