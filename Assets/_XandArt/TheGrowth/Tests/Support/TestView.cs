using R3;
using TheGrowth.Architecture.MVVM;

namespace TheGrowth.Tests.Support
{
    // Вьюха-проба: подписка на TestViewModel.Value, счетчики привязки и отвязки
    public sealed class TestView : View<TestViewModel>
    {
        public int BindCount { get; private set; }

        public int UnbindCount { get; private set; }

        public int LastValue { get; private set; }

        public int Notifications { get; private set; }

        protected override void OnBind()
        {
            BindCount++;
            Source.Value.Subscribe(this, static (value, view) =>
            {
                view.LastValue = value;
                view.Notifications++;
            }).AddTo(this);
        }

        protected override void OnUnbind()
        {
            UnbindCount++;
        }
    }
}
