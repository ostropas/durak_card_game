using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Network;
using Firebase.Auth;
using ILogger = UnityEngine.ILogger;

namespace Durak.Client.Infrastructure.Firebase
{
    public sealed class FirebaseIdTokenSource : IIdTokenSource, IGuestAccount
    {
        private const string Tag = "Firebase";

        private readonly ILogger _logger;
        private Task<AuthResult> _signIn;

        public FirebaseIdTokenSource(ILogger logger)
        {
            _logger = logger;
        }

        public async UniTask<string> GetAsync(bool forceRefresh, CancellationToken cancellation)
        {
            var auth = FirebaseAuth.DefaultInstance;
            if (auth.CurrentUser == null)
            {
                // A caller that stopped waiting does not stop the sign-in, and a second one could create another account.
                if (_signIn == null || _signIn.IsCompleted)
                {
                    _signIn = auth.SignInAnonymouslyAsync();
                }

                await _signIn.AsUniTask().AttachExternalCancellation(cancellation);
                _logger.Log(Tag, $"Signed in as {auth.CurrentUser.UserId}");
            }

            return await auth.CurrentUser.TokenAsync(forceRefresh).AsUniTask().AttachExternalCancellation(cancellation);
        }

        public void SignOut() => FirebaseAuth.DefaultInstance.SignOut();
    }
}
