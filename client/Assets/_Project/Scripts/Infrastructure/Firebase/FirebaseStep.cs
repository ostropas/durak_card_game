using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Initialization;
using Firebase;
using Firebase.Auth;
using Firebase.Crashlytics;
using ILogger = UnityEngine.ILogger;

namespace Durak.Client.Infrastructure.Firebase
{
    public sealed class FirebaseStep : IInitializationStep
    {
        private const string Tag = "Firebase";
        private static readonly TimeSpan SignInTimeout = TimeSpan.FromSeconds(5);

        private readonly ILogger _logger;

        public FirebaseStep(ILogger logger)
        {
            _logger = logger;
        }

        public async UniTask Run(CancellationToken cancellation)
        {
            try
            {
                await StartApp(cancellation);
                await SignIn(cancellation);
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                _logger.LogException(exception);
            }
        }

        private async UniTask StartApp(CancellationToken cancellation)
        {
            var status = await FirebaseApp.CheckDependenciesAsync()
                .AsUniTask()
                .AttachExternalCancellation(cancellation);
            if (status != DependencyStatus.Available)
                throw new InvalidOperationException($"Firebase cannot start: {status}");

#if UNITY_EDITOR
            EditorFirebaseApp.Create(_logger);
#endif
            // The first access creates the app, and Crashlytics starts with it.
            _ = FirebaseApp.DefaultInstance;
            // Crashlytics hooks the log, so with true every handled exception sent to ILogger.LogException would count as a crash.
            Crashlytics.ReportUncaughtExceptionsAsFatal = false;
        }

        private async UniTask SignIn(CancellationToken cancellation)
        {
            var auth = FirebaseAuth.DefaultInstance;
            if (auth.CurrentUser == null)
            {
                await auth.SignInAnonymouslyAsync()
                    .AsUniTask()
                    .Timeout(SignInTimeout)
                    .AttachExternalCancellation(cancellation);
            }

            _logger.Log(Tag, $"Signed in as {auth.CurrentUser.UserId}");
        }
    }
}
