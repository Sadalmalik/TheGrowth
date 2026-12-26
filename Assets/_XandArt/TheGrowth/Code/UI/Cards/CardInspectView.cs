using TheGrowth.UI.Root;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheGrowth.UI.Cards
{
    // Без элементов ввода: указатель вращает карту под окном
    public sealed class CardInspectView : WindowView<CardInspectViewModel>
    {
        [SerializeField]
        private TMP_Text m_Title;

        [SerializeField]
        private TMP_Text m_Description;

        public override Selectable FirstSelected => null;

        protected override void OnBind()
        {
            m_Title.text = Source.Title;
            m_Description.text = Source.Description;
            m_Description.gameObject.SetActive(!string.IsNullOrEmpty(Source.Description));
        }
    }
}
