using System.Collections.Generic;
using Durak.Client.MainMenu.Play;
using R3;
using TMPro;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Events
{
    [DisallowMultipleComponent]
    public sealed class EventsView : MonoBehaviour, IEventsView
    {
        [SerializeField] private RectTransform _list;
        [SerializeField] private EventBlock _blockPrefab;
        [SerializeField] private TMP_Text _message;

        private readonly List<EventBlock> _blocks = new();
        private readonly Subject<int> _playClicked = new();
        private readonly CompositeDisposable _clicks = new();
        private IObjectResolver _resolver;

        public Observable<int> PlayClicked => _playClicked;

        [Inject]
        public void Construct(IObjectResolver resolver) => _resolver = resolver;

        public void SetEventCount(int count)
        {
            for (var i = _blocks.Count; i < count; i++)
            {
                AddBlock(i);
            }

            for (var i = 0; i < _blocks.Count; i++)
            {
                _blocks[i].gameObject.SetActive(i < count);
            }

            _message.gameObject.SetActive(false);
        }

        public void ShowEvent(int index, GameObject picture, string title, string hint, long prize) =>
            _blocks[index].Show(picture, title, hint, prize);

        public void ShowOffer(int index, PlayOffer offer) => _blocks[index].ShowOffer(offer);

        public void ShowTimeLeft(int index, string timeLeft) => _blocks[index].ShowTimeLeft(timeLeft);

        public void ShowMessage(string message)
        {
            SetEventCount(0);
            _message.text = message;
            _message.gameObject.SetActive(true);
        }

        // Through the container: the button of a block gets its sound and its vibration from it.
        private void AddBlock(int index)
        {
            var block = _resolver.Instantiate(_blockPrefab, _list);
            block.PlayClicked
                .Subscribe((_playClicked, index), static (_, target) => target._playClicked.OnNext(target.index))
                .AddTo(_clicks);
            _blocks.Add(block);
        }

        private void OnDestroy()
        {
            _clicks.Dispose();
            _playClicked.Dispose();
        }
    }
}
