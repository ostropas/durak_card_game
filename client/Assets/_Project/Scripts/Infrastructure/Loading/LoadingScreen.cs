using UnityEngine;

namespace Durak.Client.Infrastructure.Loading
{
    public sealed class LoadingScreen : MonoBehaviour, ILoadingScreen
    {
        [SerializeField] private RectTransform _progressFill;

        public void Show()
        {
            Report(0f);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        public void Report(float value)
        {
            _progressFill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
        }
    }
}
