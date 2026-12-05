using System.Collections;
using System.IO;
using UnityEngine;

namespace PinkBackrooms
{
    /// Debug only: shows the sick, the stain line, the blood and the tooth, and photographs them to Tools~/playtest/fx_*.png.
    public class FxShot : MonoBehaviour
    {
        IEnumerator Start()
        {
            var d = BathroomDirector.Instance;
            while (!d) { yield return null; d = BathroomDirector.Instance; }
            yield return new WaitForSeconds(3.5f);
            string dir = Path.Combine(Application.dataPath, "../Tools~/playtest");
            d.FreezePlayer(true);
            if (d.sick) d.sick.gameObject.SetActive(true);
            foreach (var r in d.rimSplash) if (r) r.gameObject.SetActive(true);
            if (d.spit) d.spit.SetActive(true);
            if (d.tooth) d.tooth.SetActive(true);
            if (d.lipsBlood) d.lipsBlood.SetActive(true);
            // can you reach the rim to scrub from standing in front of the toilet?
            {
                var sb = new System.Text.StringBuilder();
                Vector3 stand = new Vector3(d.kneelEye.position.x, 1.6f, d.kneelEye.position.z);
                foreach (var tgt in new[] { d.bowlCentre.position, d.bowlCentre.position + Vector3.up * 0.05f })
                {
                    var hits = Physics.RaycastAll(stand, (tgt - stand).normalized, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    sb.AppendLine("ray to " + tgt.ToString("F2"));
                    foreach (var h in hits) sb.AppendLine("  " + h.collider.name + " trig " + h.collider.isTrigger + " d " + h.distance.ToString("F2") + " it " + (h.collider.GetComponentInParent<Interactable>() ? h.collider.GetComponentInParent<Interactable>().verb : "-"));
                }
                File.WriteAllText(Path.Combine(dir, "rim_check.txt"), sb.ToString());
            }
            Look(d, d.kneelEye.position, d.bowlCentre.position);
            for (int k = 1; k <= 3; k++)
            {
                foreach (var pr in d.sick.GetComponentsInChildren<Renderer>(true))
                {
                    int at = pr.name.IndexOf("Sick Pool ", System.StringComparison.Ordinal);
                    if (at >= 0 && int.TryParse(pr.name.Substring(at + 10, 1), out int st)) pr.gameObject.SetActive(st <= k);
                }
                yield return new WaitForSeconds(0.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "fx_unity_puke_" + k + ".png"));
                yield return new WaitForSeconds(0.4f);
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "fx_unity_toilet.png"));
            yield return new WaitForSeconds(0.5f);
            Vector3 basin = d.spit.transform.position;
            Vector3 eye = d.mirrorEye.position + Vector3.down * 0.22f + new Vector3(basin.x - d.mirrorEye.position.x, 0, basin.z - d.mirrorEye.position.z).normalized * 0.18f;
            Look(d, eye, basin);
            yield return new WaitForSeconds(0.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "fx_unity_sink.png"));
            yield return new WaitForSeconds(0.5f);
            Look(d, d.mirrorEye.position, d.mirrorCentre.position);
            yield return new WaitForSeconds(0.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "fx_unity_mirror.png"));
            yield return new WaitForSeconds(0.5f);
            if (d.lipsBlood) d.lipsBlood.SetActive(false);
            yield return new WaitForSeconds(0.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "fx_unity_mirror_nolips.png"));
            yield return new WaitForSeconds(0.5f);
            d.FreezePlayer(false);
            Destroy(gameObject);
        }

        static void Look(BathroomDirector d, Vector3 eye, Vector3 at)
        {
            Vector3 v = at - eye;
            float yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
            d.PlaceEye(eye, yaw, pitch);
        }
    }
}
