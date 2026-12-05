using System.Collections;
using System.IO;
using UnityEngine;

namespace PinkBackrooms
{
    /// Debug only: fires the jump scare and saves frames to Tools~/playtest/scare_*.png.
    public class ScareShot : MonoBehaviour
    {
        IEnumerator Start()
        {
            var d = BathroomDirector.Instance;
            while (!d) { yield return null; d = BathroomDirector.Instance; }
            yield return new WaitForSeconds(3.5f);
            string dir = Path.Combine(Application.dataPath, "../Tools~/playtest");
            d.DebugScare();
            float[] at = { 0.55f, 1.25f, 1.5f };
            float t0 = Time.time;
            for (int i = 0; i < at.Length; i++)
            {
                while (Time.time - t0 < at[i]) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "scare_" + i + ".png"));
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
