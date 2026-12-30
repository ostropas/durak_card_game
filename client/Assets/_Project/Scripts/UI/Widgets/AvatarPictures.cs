using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    [CreateAssetMenu(menuName = "Durak/Avatar Pictures", fileName = "AvatarPictures")]
    public sealed class AvatarPictures : ScriptableObject
    {
        [SerializeField, Tooltip("In the order of AvatarId.")] private Sprite[] _players;
        [SerializeField] private Sprite _bot;

        // A server newer than this client can name an avatar the client has no picture for.
        public Sprite Get(AvatarId? avatarOrNullForBot) => avatarOrNullForBot is { } avatar
            ? _players[(int)avatar < _players.Length ? (int)avatar : (int)AvatarId.Gentleman]
            : _bot;
    }
}
