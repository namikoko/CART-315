using System.Collections;
using System.IO;
using UnityEngine;

namespace PinkBackrooms
{
    /// Debug only: stands you at the ward door and saves frames of the girls getting up to Tools~/playtest/ward_*.png.
    public class WardShot : MonoBehaviour
    {
        IEnumerator Start()
        {
            HallwayDirector d = null;
            while (!d) { yield return null; d = FindFirstObjectByType<HallwayDirector>(); }
            d.DebugWard();
            string dir = Path.Combine(Application.dataPath, "../Tools~/playtest");
            float[] at = { 0.2f, 0.9f, 1.6f, 2.4f, 3.4f, 4.6f };
            float t0 = Time.time;
            for (int i = 0; i < at.Length; i++)
            {
                while (Time.time - t0 < at[i]) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "ward_" + i + ".png"));
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
