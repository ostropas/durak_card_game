using VContainer;
using VContainer.Unity;

namespace Durak.Client.Infrastructure.Audio
{
    public static class MusicRegistration
    {
        public static void RegisterSceneMusic(this IContainerBuilder builder, MusicPlaylist playlist) =>
            builder.RegisterEntryPoint<SceneMusic>().WithParameter(playlist);
    }
}
