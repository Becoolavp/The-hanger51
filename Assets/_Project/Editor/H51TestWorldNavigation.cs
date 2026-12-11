using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hanger51.EditorTools
{
    // Session-local, explicit scene navigation; never saves or changes production scenes silently.
    public static class H51TestWorldNavigation
    {
        private const string Key = "H51.TestWorld.PreviousSceneSetup.v1";
        private const string TestRoot = "Assets/_Project/GeneratedAircraft/";
        [Serializable] private sealed class SavedSetup { public Entry[] scenes; }
        [Serializable] private sealed class Entry { public string path; public bool loaded, active; }

        public static bool PrepareToOpenTest()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                PrefabStageUtility.GetCurrentPrefabStage() != null)
            { Debug.LogWarning("H51: exit Play/Prefab mode and finish compilation first."); return false; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Length == 0) return false;
            // Switching between generated test worlds must not replace the original return target.
            if (setup.Any(x => x.isActive && x.path.StartsWith(TestRoot, StringComparison.Ordinal)))
                return true;
            if (setup.Any(x => string.IsNullOrEmpty(x.path) ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(x.path) == null))
            {
                EditorUtility.DisplayDialog("Hanger 51", "Save all untitled scenes to a scene file before launching a test.", "OK");
                return false;
            }
            SessionState.SetString(Key, JsonUtility.ToJson(new SavedSetup {
                scenes = setup.Select(x => new Entry { path = x.path, loaded = x.isLoaded, active = x.isActive }).ToArray()
            }));
            return true;
        }

        [MenuItem("Hanger 51/Aircraft Development/Return to Previous World")]
        public static void Return()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("H51: stop Play mode, then choose Return to Previous World."); return; }
            if (EditorApplication.isCompiling || PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            try
            {
                var json = SessionState.GetString(Key, "");
                var saved = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<SavedSetup>(json);
                if (saved == null || saved.scenes == null || saved.scenes.Length == 0)
                {
                    // No captured history for test scenes opened by older code. Offer an explicit choice.
                    EditorUtility.DisplayDialog("Hanger 51", "No previous scene was recorded. Select your saved world (for example Assets/sofar.unity) in the Project window and open it.", "OK");
                    return;
                }
                if (saved.scenes.Any(x => string.IsNullOrEmpty(x.path) ||
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(x.path) == null))
                    throw new InvalidOperationException("A previously open scene is missing or moved. Open the saved world manually.");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.RestoreSceneManagerSetup(saved.scenes.Select(x => new SceneSetup {
                    path = x.path, isLoaded = x.loaded, isActive = x.active
                }).ToArray());
                SessionState.EraseString(Key);
                Debug.Log("H51: returned to previous saved scene setup.");
            }
            catch (Exception e) { Debug.LogError("H51 return failed: " + e.Message); }
        }
    }
}
