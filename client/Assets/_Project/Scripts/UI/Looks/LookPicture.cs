using System;
using Durak.Client.Infrastructure.Localization;
using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.UI.Looks
{
    [Serializable]
    public struct LookPicture
    {
        [SerializeField] private LookId _look;
        [SerializeField] private TextId _name;
        [SerializeField] private Sprite _picture;
        [SerializeField, Tooltip("The Addressables address of a felt as large as the screen. A card back has none.")] private string _feltAddress;

        public LookId Look => _look;
        public TextId Name => _name;
        public Sprite Picture => _picture;
        public string FeltAddress => _feltAddress;
    }
}
