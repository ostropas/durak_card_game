using System;
using System.Linq;
using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.UI.Looks
{
    [CreateAssetMenu(menuName = "Durak/Look Pictures", fileName = "LookPictures")]
    public sealed class LookPictures : ScriptableObject
    {
        [SerializeField, Tooltip("The first look of each kind belongs to every player.")] private LookPicture[] _looks;

        public bool Has(LookId look) => IndexOf(look) >= 0;

        // A server newer than this client can put a look to use the client has no picture for.
        public LookPicture Get(LookId look) =>
            IndexOf(look) is var index and >= 0 ? _looks[index] : _looks.First(picture => LookRules.KindOf(picture.Look) == LookRules.KindOf(look));

        private int IndexOf(LookId look) => Array.FindIndex(_looks, picture => picture.Look == look);
    }
}
