using System;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Firebase;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.Root.Player
{
    public sealed class CheatService : IDisposable
    {
        private const string Tag = "Cheats";

        private readonly ReactiveProperty<CheatState> _state = new(CheatState.Ready);
        private readonly IApiClient _api;
        private readonly IGuestAccount _account;
        private readonly IProfileStore _store;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public CheatService(IApiClient api, IGuestAccount account, IProfileStore store, ILogger logger, IScopeLifetime lifetime)
        {
            _api = api;
            _account = account;
            _store = store;
            _logger = logger;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<CheatState> State => _state;

        public void Dispose() => _state.Dispose();

        public void AddCoins(int coins) => SendAsync(new Cheat(Guid.NewGuid(), Coins: coins)).Forget();

        public void AddCrystals(int crystals) => SendAsync(new Cheat(Guid.NewGuid(), Crystals: crystals)).Forget();

        public void SetRating(int rating) => SendAsync(new Cheat(Guid.NewGuid(), Rating: rating)).Forget();

        // The next launch signs in as a new guest, whom the server gives the progress of a new player.
        public void ResetProgressAndQuit()
        {
            _account.SignOut();
            _store.Clear();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }

        private async UniTaskVoid SendAsync(Cheat cheat)
        {
            _state.Value = CheatState.Sending;
            try
            {
                await _api.PostCheatAsync(cheat, _lifetime.Token);
                _state.Value = CheatState.Ready;
            }
            catch (Exception) when (_lifetime.Token.IsCancellationRequested)
            {
            }
            catch (ApiRefusalException refusal)
            {
                _logger.LogWarning(Tag, $"The server refused: {refusal.Message}");
                _state.Value = CheatState.Refused;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(Tag, $"The server did not answer: {exception.Message}");
                _state.Value = CheatState.Unanswered;
            }
        }
    }
}
