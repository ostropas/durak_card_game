using Durak.Client.Infrastructure.Network.Recording;
using UnityEditor;

namespace Durak.Client.Editor.Network
{
    [InitializeOnLoad]
    public static class RecordedMatchMenu
    {
        private const string RecordPath = "Durak/Recorded Match/Record Matches";
        private const string PlayPath = "Durak/Recorded Match/Play...";

        static RecordedMatchMenu() => EditorApplication.playModeStateChanged += ForgetPlayedFile;

        [MenuItem(RecordPath)]
        private static void ToggleRecording() => EditorMatchRecordings.Records = !EditorMatchRecordings.Records;

        [MenuItem(RecordPath, true)]
        private static bool ValidateRecording()
        {
            Menu.SetChecked(RecordPath, EditorMatchRecordings.Records);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        [MenuItem(PlayPath)]
        private static void Play()
        {
            var file = EditorUtility.OpenFilePanel("Play a recorded match", EditorMatchRecordings.Directory, MatchRecordingFile.Extension);
            if (file.Length == 0)
            {
                return;
            }

            EditorMatchRecordings.PlayedFile = file;
            EditorApplication.EnterPlaymode();
        }

        [MenuItem(PlayPath, true)]
        private static bool ValidatePlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorUtility.scriptCompilationFailed;

        private static void ForgetPlayedFile(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorMatchRecordings.PlayedFile = string.Empty;
            }
        }
    }
}
