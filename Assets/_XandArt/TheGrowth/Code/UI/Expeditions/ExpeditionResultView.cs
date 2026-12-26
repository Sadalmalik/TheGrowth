using R3;
using TheGrowth.Architecture.MVVM;
using TheGrowth.UI.Root;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheGrowth.UI.Expeditions
{
    public sealed class ExpeditionResultView : WindowView<ExpeditionResultViewModel>
    {
        [SerializeField]
        private TMP_Text m_Title;

        [SerializeField]
        private Image m_Panel;

        [SerializeField]
        private Sprite m_VictoryPanel;

        [SerializeField]
        private Sprite m_DefeatPanel;

        [SerializeField]
        private Button m_ContinueButton;

        public TMP_Text Title => m_Title;
        public Button ContinueButton => m_ContinueButton;

        protected override void OnBind()
        {
            m_Title.text = Source.Title;
            m_Panel.sprite = Source.IsVictory ? m_VictoryPanel : m_DefeatPanel;
            m_ContinueButton.OnClickAsObservable().Subscribe(this, static (_, view) => view.Source.Continue()).AddTo(this);
        }
    }
}
