using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.MainMenu.Events
{
    [CreateAssetMenu(menuName = "Durak/Event Looks", fileName = "EventLooks")]
    public sealed class EventLooks : ScriptableObject
    {
        [SerializeField, Tooltip("In the order of EventTheme.")] private EventLook[] _looks;

        // A server newer than this client can name a theme the client has no look for.
        public EventLook Get(EventTheme theme) =>
            _looks[(int)theme < _looks.Length ? (int)theme : (int)EventTheme.Special];
    }
}
