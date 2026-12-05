using System.Collections;
using System.IO;
using UnityEngine;

namespace PinkBackrooms
{
    /// Debug only: plays the bathroom loop by itself and saves a Game-view screenshot every second
    /// to Tools~/playtest, plus any errors to Tools~/playtest/log.txt. Added from My Ana > Debug while in Play mode.
    public class BathroomAutoplay : MonoBehaviour
    {
        public bool skipToEnd;
        string _dir; int _n; StreamWriter _log;
        BathroomDirector D => BathroomDirector.Instance;

        void Start()
        {
            _dir = Path.Combine(Application.dataPath, "../Tools~/playtest");
            Directory.CreateDirectory(_dir);
            foreach (var f in Directory.GetFiles(_dir)) File.Delete(f);
            _log = new StreamWriter(Path.Combine(_dir, "log.txt")) { AutoFlush = true };
            Application.logMessageReceived += OnLog;
            StartCoroutine(Shots());
            StartCoroutine(Play());
        }

        void OnDestroy() { Application.logMessageReceived -= OnLog; _log?.Dispose(); }

        void OnLog(string msg, string stack, LogType t)
        {
            if (t == LogType.Error || t == LogType.Exception || t == LogType.Warning)
                _log?.WriteLine($"[{Time.time:F1}] {t}: {msg}\n{stack}");
        }

        string Tag() => D ? $"L{D.loop}_{D.Current}" : "none";

        IEnumerator Shots()
        {
            while (true)
            {
                yield return new WaitForSeconds(1f);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"{_n++:000}_{Tag()}.png"));
                _log?.WriteLine($"[{Time.time:F1}] shot {_n - 1} {Tag()}");
            }
        }

        void Face(Component target, float dist = 0.9f)
        {
            if (!target || !D) return;
            Vector3 t = target.transform.position;
            Vector3 away = D.spawnPosition - t; away.y = 0;
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            Vector3 feet = t + away.normalized * dist; feet.y = D.spawnPosition.y;
            Vector3 d = t - (feet + Vector3.up * 1.55f);
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            D.StandAt(feet, yaw, pitch);
        }

        IEnumerator Play()
        {
            while (!D) yield return null;
            if (skipToEnd) D.loop = D.anaLoop;
            int lastLoop = -1;
            while (true)
            {
                yield return new WaitForSeconds(1.2f);
                if (D.loop != lastLoop) { lastLoop = D.loop; _log.WriteLine($"[{Time.time:F1}] ===== LOOP {D.loop} ====="); }
                _log.WriteLine($"[{Time.time:F1}] step {D.Current}");
                switch (D.Current)
                {
                    case BathroomDirector.Step.Water:
                        Face(D.showerHandle, 0.8f); yield return new WaitForSeconds(1f); D.UseShower(); break;
                    case BathroomDirector.Step.WeighBefore:
                    case BathroomDirector.Step.WeighAfter:
                        Face(D.scale, 0.8f); yield return new WaitForSeconds(0.8f); D.UseScale(); break;
                    case BathroomDirector.Step.Toilet:
                        Face(D.toilet, 0.9f); yield return new WaitForSeconds(1f); D.UseToilet(); break;
                    case BathroomDirector.Step.Scrub:
                        Face(D.rim, 0.7f);
                        for (int i = 0; i < D.scrubsNeeded + 1 && D.Current == BathroomDirector.Step.Scrub; i++) { D.Scrub(); yield return new WaitForSeconds(0.4f); }
                        break;
                    case BathroomDirector.Step.Mirror:
                        Face(D.mirror, 0.7f); yield return new WaitForSeconds(0.8f); D.UseMirror(); break;
                    case BathroomDirector.Step.Smash:
                        Face(D.mirror, 0.7f); yield return new WaitForSeconds(2f); D.UseMirror(); break;
                    case BathroomDirector.Step.Door:
                        yield return new WaitForSeconds(1f);
                        D.StandAt(D.doorThreshold, D.spawnYaw); break;
                }
            }
        }
    }
}
