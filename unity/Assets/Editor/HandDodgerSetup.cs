#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HandDodger.EditorTools
{
    /// <summary>
    /// Menu: Hand Dodger > Setup Project.
    /// Checks that URP is active, turns on HDR (needed for the glow), creates the game scene,
    /// adds it to the build settings and opens it. After that, just press Play.
    /// </summary>
    public static class HandDodgerSetup
    {
        const string ScenePath = "Assets/Scenes/HandDodger.unity";

        [MenuItem("Hand Dodger/Setup Project (run this first)")]
        public static void SetupProject()
        {
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null)
            {
                EditorUtility.DisplayDialog("Hand Dodger - URP missing",
                    "This project is not using the Universal Render Pipeline.\n\n" +
                    "Please create a new project from the \"Universal 3D\" template in Unity Hub, " +
                    "then copy the Assets folder of Hand Dodger into it.", "OK");
                return;
            }

            string report = "";

            UniversalRenderPipelineAsset urp = rp as UniversalRenderPipelineAsset;
            if (urp != null && !urp.supportsHDR)
            {
                urp.supportsHDR = true;
                EditorUtility.SetDirty(urp);
                report += "- Turned on HDR in the URP asset (needed for glow)\n";
            }

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                report += "- Switched colour space to Linear\n";
            }

            PlayerSettings.productName = "Hand Dodger";
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            report += "- Player settings: name, run-in-background, 1600x900 window\n";

            // Runtime-created materials can lose their shader variants in player builds. A small material that
            // uses emission, stored in Resources, tells the build to keep the emission variant of URP/Lit.
            Directory.CreateDirectory("Assets/Resources/HandDodger");
            const string keeperPath = "Assets/Resources/HandDodger/EmissionKeeper.mat";
            if (rp.defaultMaterial != null && AssetDatabase.LoadAssetAtPath<Material>(keeperPath) == null)
            {
                Material keeper = new Material(rp.defaultMaterial);
                keeper.EnableKeyword("_EMISSION");
                keeper.SetColor("_EmissionColor", Color.white);
                AssetDatabase.CreateAsset(keeper, keeperPath);
                report += "- Added a small material so player builds keep the glow shader variant\n";
            }

            Directory.CreateDirectory("Assets/Scenes");
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Hand Dodger").AddComponent<GameBootstrap>();

            // fog is saved with the scene so player builds keep the fog shader variants
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Void;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 150f;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            report += "- Created " + ScenePath + " and added it to Build Settings\n";

            Debug.Log("Hand Dodger setup complete:\n" + report + "\nPress Play. (Optional: start python/gesture_sender.py for hand control.)");
            EditorUtility.DisplayDialog("Hand Dodger - ready", report + "\nPress Play to start.\n\nFor hand control, run  python gesture_sender.py  in the python folder.", "OK");
        }

        [MenuItem("Hand Dodger/Open Game Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath))
            {
                SetupProject();
                return;
            }
            EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
#endif
