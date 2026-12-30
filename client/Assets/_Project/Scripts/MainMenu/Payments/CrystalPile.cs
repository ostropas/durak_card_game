using UnityEngine;

namespace Durak.Client.MainMenu.Payments
{
    [DisallowMultipleComponent]
    public sealed class CrystalPile : MonoBehaviour
    {
        private const int MediumFrom = 500;
        private const int LargeFrom = 1000;

        [SerializeField] private GameObject _small;
        [SerializeField] private GameObject _medium;
        [SerializeField] private GameObject _large;

        public void Show(int crystals)
        {
            _small.SetActive(crystals < MediumFrom);
            _medium.SetActive(crystals is >= MediumFrom and < LargeFrom);
            _large.SetActive(crystals >= LargeFrom);
        }
    }
}
