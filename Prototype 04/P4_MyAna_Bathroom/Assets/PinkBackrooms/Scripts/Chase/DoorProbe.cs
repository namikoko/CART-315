using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// Debug only: in the kitchen chase, holds Ana off, waits for the front door to burst open, walks you out through it, and writes whether the corridor loaded.
    public class DoorProbe : MonoBehaviour
    {
        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            string log = "";
            float t0 = Time.time;
            KitchenDirector d = null;
            while (Time.time - t0 < 12f)
            {
                foreach (var c in FindObjectsByType<AnaChaser>(FindObjectsSortMode.None)) c.enabled = false;
                d = KitchenDirector.Instance;
                if (d && d.door && d.door.hinge && d.door.hinge.localEulerAngles.y > 200f) break;
                yield return null;
            }
            if (d && d.door && d.door.hinge)
            {
                var g = d.door.hinge.parent;
                log += $"door angle {d.door.hinge.localEulerAngles.y:F0} after {Time.time - t0:F1}s\n";
                var cc = d.player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                d.player.position = g.TransformPoint(new Vector3(0, 0.05f, 0.6f));
                if (cc) cc.enabled = true;
                for (float t = 0; t < 1.5f && d && d.player; t += Time.deltaTime)
                {
                    foreach (var c in FindObjectsByType<AnaChaser>(FindObjectsSortMode.None)) c.enabled = false;
                    if (cc) cc.Move(-g.forward * 2.5f * Time.deltaTime);
                    yield return null;
                }
                if (d && d.player) log += $"player local {g.InverseTransformPoint(d.player.position):F2}\n";
            }
            else log += "no kitchen door found\n";
            yield return new WaitForSeconds(2f);
            log += "scene now: " + SceneManager.GetActiveScene().name;
            File.WriteAllText(Path.Combine(Application.dataPath, "../Tools~/playtest/door_probe.txt"), log);
            Destroy(gameObject);
        }
    }
}
