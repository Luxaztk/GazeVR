using System.Linq;
using ParticleCourse.GazeDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ParticleCourse.GazeDemo.Editor
{
    [InitializeOnLoad]
    public static class GazeDemoSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Exercise02_GazeInteraction.unity";

        static GazeDemoSceneBuilder()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                EditorApplication.delayCall += BuildSceneIfMissing;
            }
        }

        private static void BuildSceneIfMissing()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                BuildScene();
            }
        }

        [MenuItem("Tools/Particle Course/Build Exercise 02 Gaze Scene")]
        public static void BuildScene()
        {
            Scene originalScene = SceneManager.GetActiveScene();
            bool preserveOpenScene = originalScene.IsValid() && !string.IsNullOrEmpty(originalScene.path);
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                preserveOpenScene ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.027f, 0.067f, 0.122f);
            camera.orthographic = true;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            GameObject demo = new GameObject("OpenFace Gaze Demo");
            demo.AddComponent<UdpGazeReceiver>();
            demo.AddComponent<GazeDemoView>();
            demo.AddComponent<GazeDemoController>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            if (preserveOpenScene)
            {
                EditorSceneManager.CloseScene(scene, true);
                SceneManager.SetActiveScene(originalScene);
            }

            EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
            if (current.All(item => item.path != ScenePath))
            {
                EditorBuildSettings.scenes = current
                    .Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) })
                    .ToArray();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"GAZE_DEMO_SCENE_READY path={ScenePath}");
        }
    }
}
