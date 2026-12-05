using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// Debug only: starts the chase, stands still until she catches you, and saves frames to Tools~/playtest/caught_*.png.
    public class CaughtShot : MonoBehaviour
    {
        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            ChaseState.Active = true; ChaseState.Caught = 0;
            SceneManager.LoadScene("Kitchen");
            string dir = Path.Combine(Application.dataPath, "../Tools~/playtest");
            Directory.CreateDirectory(dir);
            AnaChaser ana = null;
            while (!ana || !ana.Caught) { yield return null; if (!ana) ana = FindFirstObjectByType<AnaChaser>(); }
            float[] at = { 0.08f, 0.35f, 0.75f, 0.95f, 1.15f, 1.6f };
            float t0 = Time.time;
            for (int i = 0; i < at.Length; i++)
            {
                while (Time.time - t0 < at[i]) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "caught_" + i + ".png"));
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
