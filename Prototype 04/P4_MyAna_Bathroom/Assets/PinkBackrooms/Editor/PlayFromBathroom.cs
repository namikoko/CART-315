using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PinkBackrooms.EditorTools
{
    /// Pressing Play always starts in the bathroom: the jump scare, then the chase.
    [InitializeOnLoad]
    static class PlayFromBathroom
    {
        const string Path = "Assets/PinkBackrooms/Scenes/Bedroom.unity";   // the game starts in your bed
        static PlayFromBathroom()
        {
            Set();
            EditorApplication.delayCall += Set;
            EditorApplication.playModeStateChanged -= OnState;
            EditorApplication.playModeStateChanged += OnState;
        }
        static void OnState(PlayModeStateChange s) { if (s == PlayModeStateChange.ExitingEditMode) Set(); }
        static void Set()
        {
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
            if (scene) EditorSceneManager.playModeStartScene = scene;
            else Debug.LogWarning("[My Ana] Bathroom scene not found for Play start");
        }
    }
}
