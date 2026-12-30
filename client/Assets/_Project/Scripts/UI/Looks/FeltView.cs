using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.UI.Looks
{
    [DisallowMultipleComponent]
    public sealed class FeltView : MonoBehaviour
    {
        [SerializeField] private RawImage _felt;

        public void Show(Texture felt) => _felt.texture = felt;
    }
}
