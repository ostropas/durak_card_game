using Durak.Client.Infrastructure.Initialization;
using VContainer;
#if UNITY_EDITOR
using Durak.Client.Infrastructure.Network.Recording;
using VContainer.Unity;
#endif

namespace Durak.Client.Infrastructure.Network
{
    public static class RealtimeClientRegistration
    {
        public static void RegisterRealtimeClient(this IContainerBuilder builder)
        {
#if UNITY_EDITOR
            if (EditorMatchRecordings.PlayedFile.Length > 0)
            {
                builder.Register<RecordedMatchClient>(Lifetime.Singleton)
                    .WithParameter(MatchRecordingFile.Read(EditorMatchRecordings.PlayedFile))
                    .As<IInitializationStep, IConnectionStatusModel, IRealtimeClient>();
                return;
            }

            if (EditorMatchRecordings.Records)
            {
                builder.RegisterEntryPoint<MatchRecorder>().WithParameter(EditorMatchRecordings.Directory);
            }
#endif
            builder.Register<RealtimeClient>(Lifetime.Singleton).As<IInitializationStep, IConnectionStatusModel, IRealtimeClient>();
        }
    }
}
