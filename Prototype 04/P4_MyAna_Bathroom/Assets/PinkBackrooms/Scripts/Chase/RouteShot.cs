using System.Collections;
using System.IO;
using UnityEngine;

namespace PinkBackrooms
{
    /// Debug only: walks the camera down the corridor and saves a frame in each part to Tools~/playtest/route_*.png.
    public class RouteShot : MonoBehaviour
    {
        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            ChaseState.EndMorgue = false; ChaseState.Arrived = false; ChaseState.Active = true;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Hallway") UnityEngine.SceneManagement.SceneManager.LoadScene("Hallway");
            ChaseRoute r = null;
            while (!r) { yield return null; r = FindFirstObjectByType<ChaseRoute>(); }
            yield return new WaitForSeconds(0.8f);
            r.enabled = false;
            foreach (var c in FindObjectsByType<AnaChaser>(FindObjectsSortMode.None)) c.enabled = false;
            if (r.player.GetComponent("FPController") is Behaviour fp) fp.enabled = false;
            var cc = r.player.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            foreach (var fx in FindObjectsByType<ChaseFX>(FindObjectsSortMode.None)) fx.enabled = false;
            var cam = Camera.main.transform;
            string dir = Path.Combine(Application.dataPath, "../Tools~/playtest");
            float[] zs = { 3f, 12.5f, 24.5f, 43.5f, 53f, 59f, 64f, 70.5f, 73.5f, 79.5f };
            for (int i = 0; i < zs.Length; i++)
            {
                cam.position = new Vector3(0, 1.6f, zs[i]);
                cam.rotation = Quaternion.Euler(zs[i] > 70f ? 28f : 8f, 0, 0);
                yield return new WaitForSeconds(0.35f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "route_" + i + ".png"));
                yield return new WaitForSeconds(0.2f);
            }
            // your door: shut, then open, looking through it
            cam.position = new Vector3(0, 1.6f, r.endZ - 1.6f); cam.rotation = Quaternion.Euler(4f, 0, 0);
            yield return new WaitForSeconds(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "route_door0.png"));
            yield return new WaitForSeconds(0.3f);
            r.OpenTheDoor();
            yield return new WaitForSeconds(0.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "route_door1.png"));
            yield return new WaitForSeconds(0.2f);
            if (r.hud) r.hud.Shout("JUMP  [SPACE]", 1.2f);
            yield return new WaitForSeconds(0.1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "route_jump.png"));
            yield return new WaitForSeconds(0.3f);
            Destroy(gameObject);
        }
    }
}
