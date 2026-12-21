using R3;
using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    // A click only reports intent: the selection changes when the presenter calls Select.
    [DisallowMultipleComponent]
    public sealed class TabBar : MonoBehaviour, ITabBarView
    {
        [SerializeField] private TabButton[] _tabs;

        private Observable<int> _tabClicked;

        public Observable<int> TabClicked => _tabClicked ??= MergeTabClicks();

        public void Select(int index)
        {
            for (var i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].SetSelected(i == index);
            }
        }

        public void SetBadge(int index, int count) => _tabs[index].SetBadge(count);

        private Observable<int> MergeTabClicks()
        {
            var clicks = new Observable<int>[_tabs.Length];
            for (var i = 0; i < _tabs.Length; i++)
            {
                clicks[i] = _tabs[i].Clicked.Select(i, static (_, index) => index);
            }

            return Observable.Merge(clicks).Share();
        }
    }
}
