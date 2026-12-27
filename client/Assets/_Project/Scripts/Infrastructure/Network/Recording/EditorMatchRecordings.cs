#if UNITY_EDITOR
using UnityEditor;

namespace Durak.Client.Infrastructure.Network.Recording
{
    public static class EditorMatchRecordings
    {
        public const string Directory = "Recordings";

        private const string RecordsKey = "Durak.MatchRecordings.Records";
        private const string PlayedFileKey = "Durak.MatchRecordings.PlayedFile";

        public static bool Records
        {
            get => EditorPrefs.GetBool(RecordsKey, false);
            set => EditorPrefs.SetBool(RecordsKey, value);
        }

        public static string PlayedFile
        {
            get => SessionState.GetString(PlayedFileKey, string.Empty);
            set => SessionState.SetString(PlayedFileKey, value);
        }
    }
}
#endif
