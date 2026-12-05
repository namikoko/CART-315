using System.Collections;
using System.IO;
using UnityEngine;

namespace PinkBackrooms
{
    /// Debug only: after the bathroom scare, looks at the open door and saves a frame.
    public class DoorLook : MonoBehaviour
    {
        IEnumerator Start()
        {
            var d = FindFirstObjectByType<BathroomDirector>();
            yield return new WaitForSeconds(7f);
            foreach (var c in FindObjectsByType<AnaChaser>(FindObjectsSortMode.None)) c.enabled = false;
            var cam = Camera.main.transform;
            if (d && d.player.GetComponent("FPController") is Behaviour fp) fp.enabled = false;
            cam.position = d.spawnPosition + Vector3.up * 1.6f + Vector3.forward * 0.6f;
            cam.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            yield return new WaitForSeconds(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "../Tools~/playtest/bath_door.png"));
            Destroy(gameObject);
        }
    }
}
