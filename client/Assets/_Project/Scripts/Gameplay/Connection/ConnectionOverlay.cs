using UnityEngine;

namespace Durak.Client.Gameplay.Connection
{
    // Covers the screen and its windows, and takes every tap.
    [DisallowMultipleComponent]
    public sealed class ConnectionOverlay : MonoBehaviour
    {
        public void SetShown(bool shown) => gameObject.SetActive(shown);
    }
}
