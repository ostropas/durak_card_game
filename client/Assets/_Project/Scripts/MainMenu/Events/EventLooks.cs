using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.MainMenu.Events
{
    [CreateAssetMenu(menuName = "Durak/Event Looks", fileName = "EventLooks")]
    public sealed class EventLooks : ScriptableObject
    {
        [SerializeField, Tooltip("In the order of EventTheme.")] private EventLook[] _looks;

        public EventLook Get(EventTheme theme) =>
            _looks[(int)theme < _looks.Length ? (int)theme : (int)EventTheme.Special];
    }
}
