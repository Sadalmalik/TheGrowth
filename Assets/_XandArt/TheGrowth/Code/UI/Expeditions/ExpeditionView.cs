using System;
using R3;
using TheGrowth.Architecture.MVVM;
using TheGrowth.UI.Root;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheGrowth.UI.Expeditions
{
    // Ходы - число и фаза луны; фокус не берет: геймпад управляет полем
    public sealed class ExpeditionView : WindowView<ExpeditionViewModel>
    {
        [SerializeField]
        private TMP_Text m_Turns;

        [SerializeField]
        private Image m_Moon;

        [SerializeField]
        [Tooltip("From the largest number of turns to the smallest")]
        private MoonPhase[] m_Phases = Array.Empty<MoonPhase>();

        [SerializeField]
        private Button m_SkipButton;

        public TMP_Text Turns => m_Turns;
        public Button SkipButton => m_SkipButton;

        public override Selectable FirstSelected => null;

        protected override void OnBind()
        {
            Source.TurnsLeft.Subscribe(this, static (turns, view) => view.SetTurns(turns)).AddTo(this);
            Source.CanSkipTurn.Subscribe(this, static (canSkip, view) => view.m_SkipButton.interactable = canSkip).AddTo(this);
            m_SkipButton.OnClickAsObservable().Subscribe(this, static (_, view) => view.Source.SkipTurn()).AddTo(this);
        }

        private void SetTurns(int turns)
        {
            m_Turns.text = turns.ToString();
            foreach (var phase in m_Phases)
            {
                if (turns < phase.MinTurns)
                    continue;

                m_Moon.sprite = phase.Sprite;
                return;
            }
        }

        [Serializable]
        private struct MoonPhase
        {
            [SerializeField]
            private int m_MinTurns;

            [SerializeField]
            private Sprite m_Sprite;

            public int MinTurns => m_MinTurns;
            public Sprite Sprite => m_Sprite;
        }
    }
}
