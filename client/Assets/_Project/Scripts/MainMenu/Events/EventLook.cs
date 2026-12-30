using System;
using Durak.Client.Infrastructure.Localization;
using UnityEngine;

namespace Durak.Client.MainMenu.Events
{
    [Serializable]
    public struct EventLook
    {
        [SerializeField] private TextId _name;
        [SerializeField] private GameObject _picture;

        public TextId Name => _name;
        public GameObject Picture => _picture;
    }
}
