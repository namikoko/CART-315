using System.Collections;
using System.IO;
using UnityEngine;

namespace PinkBackrooms
{
    /// Debug only: stands you at the bathroom mirror and saves screenshots to Tools~/playtest/mirror_*.png.
    public class MirrorShot : MonoBehaviour
    {
        IEnumerator Start()
        {
            var d = BathroomDirector.Instance;
            while (!d) { yield return null; d = BathroomDirector.Instance; }
            yield return new WaitForSeconds(3.5f);    // let the intro fade finish
            string dir = Path.Combine(Application.dataPath, "../Tools~/playtest");
            Directory.CreateDirectory(dir);
            float[] yawOff = { 0f, 18f, -18f };
            for (int i = 0; i < yawOff.Length; i++)
            {
                Vector3 e = d.mirrorEye.position, c = d.mirrorCentre.position, v = c - e;
                float yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg + yawOff[i];
                float pitch = Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
                d.FreezePlayer(true);
                d.PlaceEye(e - (Quaternion.Euler(0, yaw, 0) * Vector3.forward) * (i == 0 ? 0.25f : 0.1f), yaw, pitch);
                yield return new WaitForSeconds(0.6f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"mirror_{i}.png"));
                yield return new WaitForSeconds(0.4f);
            }
            // debug dump
            var sb = new System.Text.StringBuilder();
            var cam = Camera.main.transform;
            sb.AppendLine("eye " + cam.position.ToString("F3"));
            foreach (var fr in FindObjectsByType<FakeReflection>(FindObjectsSortMode.None))
            {
                var rc = fr.GetComponentInChildren<Camera>(true);
                sb.AppendLine("refl " + fr.name + " glass " + (fr.glass ? fr.glass.transform.position.ToString("F3") : "-") + " cam " + (rc ? rc.transform.position.ToString("F3") + " en " + rc.enabled + " near " + rc.nearClipPlane + " far " + rc.farClipPlane : "-"));
            }
            foreach (var rb in FindObjectsByType<ReflectionBody>(FindObjectsSortMode.None))
            {
                sb.AppendLine("body " + rb.name + " pos " + rb.transform.position.ToString("F3") + " active " + rb.gameObject.activeInHierarchy);
                foreach (var r in rb.GetComponentsInChildren<Renderer>(true))
                    sb.AppendLine("  r " + r.name + " en " + r.enabled + " act " + r.gameObject.activeInHierarchy + " bounds " + r.bounds.min.ToString("F3") + " " + r.bounds.max.ToString("F3") + " layer " + r.gameObject.layer);
                foreach (var t in rb.GetComponentsInChildren<Transform>(true))
                    if (t.name.Contains("Head") || t.name.Contains("Neck") || t.name.Contains("headfront") || t.name.Contains("Hips"))
                        sb.AppendLine("  b " + t.name + " " + t.position.ToString("F3") + " scale " + t.lossyScale.ToString("F3"));
            }
            // what sits between the mirror camera and her head
            foreach (var fr in FindObjectsByType<FakeReflection>(FindObjectsSortMode.None))
            {
                var rc = fr.GetComponentInChildren<Camera>(true);
                if (!rc || !fr.glass) continue;
                foreach (var target in new[] { cam.position + Vector3.up * 0.05f, cam.position + Vector3.up * 0.3f, cam.position - Vector3.up * 0.3f })
                {
                    var ray = new Ray(rc.transform.position, (target - rc.transform.position).normalized);
                    float len = (target - rc.transform.position).magnitude;
                    sb.AppendLine("ray " + fr.name + " to " + target.ToString("F2"));
                    foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    {
                        if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                        if (r.bounds.IntersectRay(ray, out float dist) && dist < len + 0.5f)
                            sb.AppendLine("   hit " + r.name + " (" + (r.transform.parent ? r.transform.parent.name : "") + ") d " + dist.ToString("F2") + " layer " + r.gameObject.layer + " mat " + (r.sharedMaterial ? r.sharedMaterial.name : "none") + " " + r.GetType().Name);
                    }
                }
            }
            foreach (var fr in FindObjectsByType<FakeReflection>(FindObjectsSortMode.None))
            {
                if (!fr.glass) continue;
                var rt = fr.glass.material.GetTexture("_BaseMap") as RenderTexture;
                if (!rt) continue;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, "rt_" + fr.name.Replace(' ', '_') + ".png"), tex.EncodeToPNG());
                sb.AppendLine("glass mat " + fr.glass.sharedMaterial.name + " shader " + fr.glass.sharedMaterial.shader.name);
            }
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && r.gameObject.activeInHierarchy && r.bounds.center.x > 1.0f && r.bounds.min.y > 1.0f)
                    sb.AppendLine("near mirror: " + r.name + " (" + (r.transform.parent ? r.transform.parent.name : "") + ") " + r.bounds.center.ToString("F2") + " size " + r.bounds.size.ToString("F2") + " " + (r.sharedMaterial ? r.sharedMaterial.name : ""));
            File.WriteAllText(Path.Combine(dir, "mirror_debug.txt"), sb.ToString());
            // experiment: lights steady on, then capture the mirror image with each change
            var fl = FindFirstObjectByType<FlickerLight>(); if (fl) fl.SetMode(FlickerLight.Mode.On);
            var lightsAll = FindObjectsByType<Light>(FindObjectsSortMode.None);
            System.Action<string> grab = (tag) => {
                foreach (var fr in FindObjectsByType<FakeReflection>(FindObjectsSortMode.None))
                {
                    var rt = fr.glass ? fr.glass.material.GetTexture("_BaseMap") as RenderTexture : null;
                    if (!rt) continue;
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(dir, "rt_" + tag + ".png"), tex.EncodeToPNG());
                }
            };
            yield return new WaitForSeconds(0.5f);
            var mirrorFr = FindFirstObjectByType<FakeReflection>();
            var rcam = mirrorFr.GetComponentInChildren<Camera>(true);
            System.Action<string> shot = (tag) => {
                rcam.Render();
                var rt = rcam.targetTexture;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, "x_" + tag + ".png"), tex.EncodeToPNG());
            };
            shot("1_base");
            bool fogWas = RenderSettings.fog; RenderSettings.fog = false; shot("2_nofog"); RenderSettings.fog = fogWas;
            foreach (var l in lightsAll) l.shadows = LightShadows.None; shot("3_noshadows");
            var amb = RenderSettings.ambientLight; RenderSettings.ambientLight = Color.white * 0.6f; shot("4_brightambient"); RenderSettings.ambientLight = amb;
            foreach (var pr in FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None)) pr.enabled = false; shot("5_noparticles");
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.gameObject.layer != 8 && !r.name.StartsWith("Paper") && !r.name.StartsWith("Tile") && r.GetComponent<FakeReflection>() == null) r.enabled = false; shot("6_onlybodywalls");
            File.WriteAllText(Path.Combine(dir, "mirror_debug.txt"), sb.ToString());
            d.FreezePlayer(false);
            Destroy(gameObject);
        }
    }
}
