using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.MainMenu.Shop
{
    // GridLayoutGroup has cells of a fixed size and asks for the width they need, so on a narrow phone it would run off the screen.
    [DisallowMultipleComponent]
    public sealed class Shelf : GridLayoutGroup
    {
        public override void CalculateLayoutInputHorizontal()
        {
            base.CalculateLayoutInputHorizontal();
            SetLayoutInputForAxis(0f, LayoutUtility.DefaultMaxSize, 0f, -1f, 0);
        }

        public override void SetLayoutHorizontal()
        {
            m_CellSize.x = (rectTransform.rect.width - m_Spacing.x * (m_ConstraintCount - 1)) / m_ConstraintCount;
            base.SetLayoutHorizontal();
        }
    }
}
