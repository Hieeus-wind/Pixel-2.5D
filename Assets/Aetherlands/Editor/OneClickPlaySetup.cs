using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherlands.Coast.Editor
{
    /// <summary>
    /// 1-Click Editor Play Mode setup utility:
    /// - Keeps EditorSceneManager.playModeStartScene pointed at 00_Bootstrap.unity by default so pressing
    ///   Unity's Play button from ANY scene launches cleanly from 00_Bootstrap.
    /// - Guards strictly against batch mode and Unity Test Runner InitTestScene so PlayMode/EditMode
    ///   test suites (CrossingTests, AppFlowPlayTests, FullProjectEndToEndPlayTests) are 100% unaffected.
    /// </summary>
    [InitializeOnLoad]
    public static class OneClickPlaySetup
    {
        public const string BootstrapScenePath = "Assets/Aetherlands/Generated/Scenes/00_Bootstrap.unity";
        public const string StartFromBootstrapPrefKey = "Aetherlands.Editor.StartPlayFromBootstrap";

        private const string MenuRoot = "Tools/Aetherlands/Play Mode/";
        private const string MenuStartFromBootstrap = MenuRoot + "Start Play From 00_Bootstrap";
        private const string MenuOpenBootstrap = MenuRoot + "Open 00_Bootstrap Scene";

        static OneClickPlaySetup()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            if (Application.isBatchMode)
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            EditorApplication.delayCall += SyncInitialState;
        }

        public static bool StartPlayFromBootstrapEnabled
        {
            get => EditorPrefs.GetBool(StartFromBootstrapPrefKey, true);
            set
            {
                EditorPrefs.SetBool(StartFromBootstrapPrefKey, value);
                SyncPlayModeStartScene();
            }
        }

        [MenuItem(MenuStartFromBootstrap, priority = 100)]
        private static void ToggleStartFromBootstrap()
        {
            bool next = !StartPlayFromBootstrapEnabled;
            StartPlayFromBootstrapEnabled = next;
            Debug.Log($"[Aetherlands] Start Play From 00_Bootstrap: {(next ? "ON" : "OFF")}.");
        }

        [MenuItem(MenuStartFromBootstrap, true)]
        private static bool ValidateStartFromBootstrap()
        {
            Menu.SetChecked(MenuStartFromBootstrap, StartPlayFromBootstrapEnabled);
            return true;
        }

        [MenuItem(MenuOpenBootstrap, priority = 120)]
        private static void OpenBootstrapScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Aetherlands] Exit Play Mode before opening 00_Bootstrap.unity.");
                return;
            }

            SceneAsset bootstrapAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootstrapScenePath);
            if (bootstrapAsset == null)
            {
                Debug.LogWarning($"[Aetherlands] '{BootstrapScenePath}' not found. Run Tools > Aetherlands > Bake App Flow & Gameplay Scenes first.");
                return;
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Single);
            }
        }

        private static void SyncInitialState()
        {
            if (Application.isBatchMode)
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            if (!EditorApplication.isPlayingOrWillChangePlaymode && !IsUnityTestRunnerSceneActive())
            {
                SyncPlayModeStartScene();
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (Application.isBatchMode)
            {
                return;
            }

            if (state == PlayModeStateChange.ExitingEditMode)
            {
                if (IsUnityTestRunnerSceneActive())
                {
                    // Never hijack Unity Test Runner's InitTestScene when running PlayMode tests.
                    EditorSceneManager.playModeStartScene = null;
                }
                else
                {
                    SyncPlayModeStartScene();
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SyncPlayModeStartScene();
            }
        }

        public static void SyncPlayModeStartScene()
        {
            if (Application.isBatchMode || IsUnityTestRunnerSceneActive())
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            if (!StartPlayFromBootstrapEnabled)
            {
                if (EditorSceneManager.playModeStartScene != null
                    && AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == BootstrapScenePath)
                {
                    EditorSceneManager.playModeStartScene = null;
                }
                return;
            }

            SceneAsset bootstrapAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootstrapScenePath);
            EditorSceneManager.playModeStartScene = bootstrapAsset;
        }

        private static bool IsUnityTestRunnerSceneActive()
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid()) continue;
                string name = scene.name;
                if (!string.IsNullOrEmpty(name) && name.StartsWith("InitTestScene"))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
