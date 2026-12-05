using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// Debug only: arrives in the bedroom from the chase, shuts the door, and saves a frame every second to Tools~/playtest/end_*.png.
    public class EndShot : MonoBehaviour
    {
        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            ChaseState.Active = true; ChaseState.Arrived = true;
            SceneManager.LoadScene("Bedroom");
            BedroomChaseEnd end = null;
            while (!end) { yield return null; end = FindFirstObjectByType<BedroomChaseEnd>(); }
            string dir = Path.Combine(Application.dataPath, "../Tools~/playtest");
            yield return new WaitForSeconds(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "end_00.png"));
            yield return new WaitForSeconds(0.5f);
            end.DebugClose();
            for (int i = 1; i <= 46; i++)
            {
                yield return new WaitForSeconds(i < 9 ? 0.5f : 1f);
                if (i == 14 || i == 17) end.DebugPress();   // try the mirror, then punch it
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"end_{i:00}.png"));
            }
            Destroy(gameObject);
        }
    }
}
