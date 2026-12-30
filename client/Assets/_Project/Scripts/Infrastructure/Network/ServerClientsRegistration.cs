using Durak.Client.Infrastructure.Initialization;
using VContainer;
#if UNITY_EDITOR
using Durak.Client.Infrastructure.Network.Recording;
using VContainer.Unity;
#endif

namespace Durak.Client.Infrastructure.Network
{
    public static class ServerClientsRegistration
    {
        public static void RegisterServerClients(this IContainerBuilder builder)
        {
#if UNITY_EDITOR
            if (EditorMatchRecordings.PlayedFile.Length > 0)
            {
                builder.Register<RecordedMatchClient>(Lifetime.Singleton)
                    .WithParameter(MatchRecordingFile.Read(EditorMatchRecordings.PlayedFile))
                    .As<IInitializationStep, IConnectionStatusModel, IRealtimeClient, IApiClient>();
                return;
            }

            if (EditorMatchRecordings.Records)
            {
                builder.RegisterEntryPoint<MatchRecorder>().WithParameter(EditorMatchRecordings.Directory);
            }
#endif
            builder.Register<RealtimeClient>(Lifetime.Singleton).As<IInitializationStep, IConnectionStatusModel, IRealtimeClient>();
            builder.Register<ApiClient>(Lifetime.Singleton).As<IApiClient>();
        }
    }
}
