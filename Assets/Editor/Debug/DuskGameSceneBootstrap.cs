using Debug = UnityEngine.Debug;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DuskEditor.Debug
{
    /// <summary>
    /// Ensures a freshly opened copy of the recovered project starts on the game scene.
    /// The project contains only one gameplay scene, so an empty Untitled tab is never
    /// a useful editor state for this project.
    /// </summary>
    [InitializeOnLoad]
    public static class DuskGameSceneBootstrap
    {
        private const string GameScenePath = "Assets/DuskNext/Scenes/DuskNext.unity";
        private const string LegacyGameScenePath = "Assets/Scenes/SampleScene.unity";

        static DuskGameSceneBootstrap()
        {
            EditorApplication.delayCall += OpenGameSceneIfUntitled;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                EditorApplication.delayCall += StartEditorHost;
            }
        }

        private static void StartEditorHost()
        {
            if (!EditorApplication.isPlaying) return;
            if (SceneManager.GetActiveScene().path != LegacyGameScenePath) return;

            NetworkManager networkManager = NetworkManager.singleton;
            if (networkManager == null)
            {
                UnityEngine.Debug.LogError("[Dusk Project] Cannot auto-host: NetworkManager.singleton is missing.");
                return;
            }

            if (NetworkServer.active || NetworkClient.active) return;

            LoginManager login = UnityEngine.Object.FindAnyObjectByType<LoginManager>();
            if (login != null)
            {
                login.OnHostClicked();
            }
            else
            {
                networkManager.StartHost();
            }
        }

        [MenuItem("Tools/Project Dusk/Open Game Scene")]
        public static void OpenGameScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                LoadGameScene();
            }
        }

        private static void OpenGameSceneIfUntitled()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            Scene activeScene = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(activeScene.path)) return;

            LoadGameScene();
        }

        private static void LoadGameScene()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            if (scene.IsValid())
            {
                UnityEngine.Debug.Log("[Dusk Project] Game scene opened: " + GameScenePath);
            }
        }
    }
}



