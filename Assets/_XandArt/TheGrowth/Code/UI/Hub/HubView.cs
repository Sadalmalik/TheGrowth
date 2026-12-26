using R3;
using TheGrowth.Architecture.MVVM;
using TheGrowth.UI.Root;
using UnityEngine;
using UnityEngine.UI;

namespace TheGrowth.UI.Hub
{
    // Фокус не берет: геймпад управляет сценой, пауза на нем - Start
    public sealed class HubView : WindowView<HubViewModel>
    {
        [SerializeField]
        private Button m_MenuButton;

        public Button MenuButton => m_MenuButton;

        public override Selectable FirstSelected => null;

        protected override void OnBind()
        {
            m_MenuButton.OnClickAsObservable().Subscribe(this, static (_, view) => view.Source.OpenMenu()).AddTo(this);
        }
    }
}
