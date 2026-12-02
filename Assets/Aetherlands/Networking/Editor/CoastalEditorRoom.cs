using UnityEditor;
using UnityEngine;

namespace Aetherlands.Networking.Editor
{
    public static class CoastalEditorRoom
    {
        private const string Preference = "Aetherlands.CoastalBenchmark.AutoJoinEditorRoom";
        private const string Menu = "Tools/Aetherlands/Auto Join Coastal Editor Room";

        [MenuItem(Menu)]
        private static void Toggle() => EditorPrefs.SetBool(Preference, !EditorPrefs.GetBool(Preference));

        [MenuItem(Menu, true)]
        private static bool Validate()
        {
            UnityEditor.Menu.SetChecked(Menu, EditorPrefs.GetBool(Preference));
            return true;
        }

        [InitializeOnEnterPlayMode]
        private static void OnEnter(EnterPlayModeOptions options)
        {
            EditorApplication.playModeStateChanged -= OnState;
            EditorApplication.playModeStateChanged += OnState;
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= OnState;
            if (!EditorPrefs.GetBool(Preference)) return;
            var session = Object.FindFirstObjectByType<CoastalSessionRunner>();
            if (session != null && session.gameObject.scene.name == "CoastalBenchmark" && session.State == CoastalSessionState.LocalSolo)
            {
                string deviceId = SystemInfo.deviceUniqueIdentifier ?? string.Empty;
                string suffix = deviceId.Length > 8 ? deviceId.Substring(0, 8) : deviceId;
                string roomName = string.IsNullOrEmpty(suffix) ? CoastalSessionConfig.DefaultRoom : "coast-editor-" + suffix;
                session.JoinSharedRoom(roomName);
            }
        }
    }
}
