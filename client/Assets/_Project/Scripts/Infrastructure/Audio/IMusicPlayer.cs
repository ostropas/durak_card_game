namespace Durak.Client.Infrastructure.Audio
{
    public interface IMusicPlayer
    {
        void Play(MusicPlaylist playlist);
        void DuckFor(float seconds);
    }
}
