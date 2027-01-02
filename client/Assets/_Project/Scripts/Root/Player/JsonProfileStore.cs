using System;
using System.IO;
using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.Root.Player
{
    public sealed class JsonProfileStore : IProfileStore
    {
        private static readonly ProfileChanged NewPlayer = new("Guest", 1000, 1000);

        private readonly string _path;
        private readonly ILogger _logger;

        public JsonProfileStore(string path, ILogger logger)
        {
            _path = path;
            _logger = logger;
        }

        public ProfileChanged Load()
        {
            if (!File.Exists(_path))
            {
                return NewPlayer;
            }

            try
            {
                var saved = JsonUtility.FromJson<SavedProfile>(File.ReadAllText(_path));
                return saved == null
                    ? NewPlayer
                    : new ProfileChanged(
                        saved.nickname,
                        saved.coins,
                        saved.rating,
                        Avatar: saved.avatar,
                        Crystals: saved.crystals,
                        CardBack: saved.cardBack,
                        Felt: saved.felt);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(nameof(JsonProfileStore), $"The stored profile cannot be read: {exception.Message}");
                return NewPlayer;
            }
        }

        public void Save(ProfileChanged profile)
        {
            var saved = new SavedProfile
            {
                nickname = profile.Nickname,
                coins = profile.Coins,
                rating = profile.Rating,
                avatar = profile.Avatar,
                crystals = profile.Crystals,
                cardBack = profile.CardBack,
                felt = profile.Felt,
            };
            File.WriteAllText(_path, JsonUtility.ToJson(saved));
        }

        public void Clear() => File.Delete(_path);

        // JsonUtility writes public fields under their own names. A file of an older version lacks the newer ones, which then keep the values set here.
        [Serializable]
        private sealed class SavedProfile
        {
            public string nickname;
            public long coins;
            public int rating;
            public AvatarId avatar;
            public long crystals;
            public LookId cardBack = LookId.EmeraldBack;
            public LookId felt = LookId.GreenFelt;
        }
    }
}
