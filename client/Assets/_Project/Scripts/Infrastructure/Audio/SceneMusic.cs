using VContainer.Unity;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class SceneMusic : IInitializable
    {
        private readonly IMusicPlayer _player;
        private readonly MusicPlaylist _playlist;

        public SceneMusic(IMusicPlayer player, MusicPlaylist playlist)
        {
            _player = player;
            _playlist = playlist;
        }

        public void Initialize() => _player.Play(_playlist);
    }
}
