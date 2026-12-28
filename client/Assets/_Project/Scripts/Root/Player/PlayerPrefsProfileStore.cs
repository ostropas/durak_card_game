using System.Globalization;
using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.Root.Player
{
    public sealed class PlayerPrefsProfileStore : IProfileStore
    {
        private const string NicknameKey = "profile.nickname";
        private const string CoinsKey = "profile.coins";
        private const string RatingKey = "profile.rating";

        private static readonly ProfileChanged NewPlayer = new("Guest", 1000, 1000);

        public ProfileChanged Load() => new(
            PlayerPrefs.GetString(NicknameKey, NewPlayer.Nickname),
            long.TryParse(PlayerPrefs.GetString(CoinsKey), NumberStyles.Integer, CultureInfo.InvariantCulture, out var coins) ? coins : NewPlayer.Coins,
            PlayerPrefs.GetInt(RatingKey, NewPlayer.Rating));

        public void Save(ProfileChanged profile)
        {
            PlayerPrefs.SetString(NicknameKey, profile.Nickname);
            // PlayerPrefs has no 64-bit integer.
            PlayerPrefs.SetString(CoinsKey, profile.Coins.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.SetInt(RatingKey, profile.Rating);
            PlayerPrefs.Save();
        }
    }
}
