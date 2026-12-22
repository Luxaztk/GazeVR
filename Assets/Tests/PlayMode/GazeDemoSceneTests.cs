using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ParticleCourse.GazeDemo.PlayModeTests
{
    public sealed class GazeDemoSceneTests
    {
        [UnityTest]
        public IEnumerator SceneBuildsRuntimeInterface()
        {
            yield return SceneManager.LoadSceneAsync("Exercise02_GazeInteraction", LoadSceneMode.Single);
            yield return null;

            Assert.That(GameObject.Find("OpenFace Gaze Demo"), Is.Not.Null);
            Assert.That(GameObject.Find("Gaze Demo Canvas"), Is.Not.Null);
            Assert.That(GameObject.Find("Live camera panel"), Is.Not.Null);
            Assert.That(GameObject.Find("Gaze analytics panel"), Is.Not.Null);
            Assert.That(GameObject.Find("OpenFace frame"), Is.Not.Null);
            Assert.That(GameObject.Find("Gaze position plot"), Is.Not.Null);
            Transform[] allUiTransforms = GameObject.Find("Gaze Demo Canvas")
                .GetComponentsInChildren<Transform>(true);
            Assert.That(allUiTransforms.Any(item => item.name == "Activated effect"), Is.True);

            if (!Application.isBatchMode)
            {
                yield return new WaitForEndOfFrame();
                string screenshotPath = Path.GetFullPath(
                    Path.Combine(Application.dataPath, "../Temp/GazeDemoVisual.png"));
                ScreenCapture.CaptureScreenshot(screenshotPath);
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.That(File.Exists(screenshotPath), Is.True);
            }
        }
    }
}
