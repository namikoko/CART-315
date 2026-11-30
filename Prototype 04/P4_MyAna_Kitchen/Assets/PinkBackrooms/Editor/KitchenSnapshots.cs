using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PinkBackrooms.EditorTools
{
    /// Debug helper: photographs the kitchen from a few fixed spots into Tools~/snapshots, doors opened,
    /// so the props can be checked without walking around in Play mode.
    public static class KitchenSnapshots
    {
        struct Shot { public string name; public Vector3 pos; public Vector3 look; public float fov; }

        [MenuItem("My Ana/Debug/Take Kitchen Snapshots", priority = 100)]
        public static void Take()
        {
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Tools~", "snapshots");
            Directory.CreateDirectory(dir);

            var opened = new (string path, float yaw)[] { ("Pantry/Pantry Hinge", 100f), ("Front Door/Door Hinge", -95f) };
            var restore = new System.Collections.Generic.List<(Transform, Quaternion)>();
            foreach (var (path, yaw) in opened)
            {
                var t = Find(path);
                if (!t) continue;
                restore.Add((t, t.localRotation));
                t.localRotation = Quaternion.Euler(0, yaw, 0);
            }

            var shots = new[]
            {
                new Shot { name = "1_table", pos = new Vector3(1.2f, 1.35f, -1.45f), look = new Vector3(1.2f, 0.75f, -0.55f), fov = 55 },
                new Shot { name = "2_counter_kettle", pos = new Vector3(0.0f, 1.45f, 0.9f), look = new Vector3(0.1f, 1.0f, 2.3f), fov = 60 },
                new Shot { name = "3_fridge_notes", pos = new Vector3(1.95f, 1.45f, 0.75f), look = new Vector3(1.95f, 1.2f, 2.5f), fov = 60 },
                new Shot { name = "4_notes_close", pos = new Vector3(1.7f, 1.5f, 1.1f), look = new Vector3(1.6f, 1.35f, 2.0f), fov = 50 },
                new Shot { name = "5_pantry", pos = new Vector3(-1.6f, 1.4f, -0.2f), look = new Vector3(-2.8f, 1.0f, -0.2f), fov = 60 },
                new Shot { name = "6_front_door", pos = new Vector3(-1.0f, 1.6f, -1.6f), look = new Vector3(-1.0f, 0.3f, -3.1f), fov = 60 },
                new Shot { name = "7_room", pos = new Vector3(-2.4f, 1.6f, -1.9f), look = new Vector3(1.5f, 0.9f, 1.0f), fov = 70 },
            };

            var go = new GameObject("Snapshot Camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            var rt = new RenderTexture(960, 540, 24);
            cam.targetTexture = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            foreach (var s in shots)
            {
                cam.transform.position = s.pos;
                cam.transform.LookAt(s.look);
                cam.fieldOfView = s.fov;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, s.name + ".png"), tex.EncodeToPNG());
            }
            // ---- after the binge: trash on the table, junk in the fridge and pantry
            var toggles = new System.Collections.Generic.List<(GameObject, bool)>();
            void Set(GameObject g, bool on) { if (!g) return; toggles.Add((g, g.activeSelf)); g.SetActive(on); }
            foreach (var t in AllNamed("Wrappers (binge)")) foreach (Transform c in t) Set(c.gameObject, true);
            foreach (var t in AllNamed("Spread")) Set(t.gameObject, false);
            foreach (var t in AllNamed("Stock")) Set(t.gameObject, false);
            foreach (var t in AllNamed("Junk")) Set(t.gameObject, true);
            var fridgeHinge = Find("Fridge/Door Hinge");
            Quaternion fr0 = fridgeHinge ? fridgeHinge.localRotation : Quaternion.identity;
            if (fridgeHinge) fridgeHinge.localRotation = Quaternion.Euler(0, -105, 0);
            var after = new[]
            {
                new Shot { name = "8_after_table", pos = new Vector3(1.2f, 1.6f, -1.6f), look = new Vector3(1.2f, 0.5f, -0.5f), fov = 60 },
                new Shot { name = "9_after_fridge", pos = new Vector3(1.95f, 1.25f, 0.95f), look = new Vector3(1.95f, 0.85f, 2.3f), fov = 60 },
                new Shot { name = "10_after_pantry", pos = new Vector3(-1.6f, 1.3f, -0.2f), look = new Vector3(-2.8f, 0.9f, -0.2f), fov = 60 },
            };
            foreach (var s2 in after) Render(cam, rt, tex, s2, dir);
            if (fridgeHinge) fridgeHinge.localRotation = fr0;
            for (int i = toggles.Count - 1; i >= 0; i--) toggles[i].Item1.SetActive(toggles[i].Item2);

            // ---- what she holds, seen from her eyes at the moment she drinks or bites
            var player = Object.FindFirstObjectByType<PlayerInteractor>();
            if (player)
            {
                var eye = player.cam.transform;
                foreach (var c in Object.FindObjectsByType<KitchenConsume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (!c.held) continue;
                    var h = c.held.transform;
                    var p0 = h.localPosition; var r0 = h.localRotation;
                    h.localPosition = c.drink ? new Vector3(0.02f, -0.12f, 0.38f) : new Vector3(0.0f, -0.07f, 0.3f);
                    h.localRotation = Quaternion.Euler(c.holdTilt, 200, 0);
                    c.held.SetActive(true);
                    cam.transform.SetPositionAndRotation(eye.position, eye.rotation);
                    cam.fieldOfView = player.cam.fieldOfView;
                    cam.nearClipPlane = player.cam.nearClipPlane;
                    cam.Render();
                    Save(rt, tex, Path.Combine(dir, "held_" + c.held.name.Replace(" ", "_") + ".png"));
                    c.held.SetActive(false);
                    h.localPosition = p0; h.localRotation = r0;
                }
            }

            // ---- the stream: what the laptop shows, resting and mid-bite, then the laptop seen from her chair
            var pup = Object.FindFirstObjectByType<StreamerPuppet>(FindObjectsInactive.Include);
            if (pup && pup.streamCam)
            {
                var srt = new RenderTexture(768, 512, 24) { antiAliasing = 4 };
                var stex = new Texture2D(768, 512, TextureFormat.RGB24, false);
                var sc = pup.streamCam;
                sc.targetTexture = srt;
                pup.PoseArms(pup.restR.position, pup.restL.position);
                sc.Render(); Save(srt, stex, Path.Combine(dir, "11_stream.png"));
                pup.PoseArms(pup.BitePoint(), pup.grabL.position);
                sc.Render(); Save(srt, stex, Path.Combine(dir, "12_stream_bite.png"));
                var muk = Object.FindFirstObjectByType<MukbangScreen>(FindObjectsInactive.Include);
                if (muk && muk.screen && player)
                {
                    var m = muk.screen.sharedMaterial;
                    var b0 = m.GetTexture("_BaseMap"); var e0 = m.GetTexture("_EmissionMap");
                    var c0 = m.GetColor("_EmissionColor"); var bc0 = m.GetColor("_BaseColor");
                    m.SetTexture("_BaseMap", srt); m.SetTexture("_EmissionMap", srt);
                    m.SetColor("_BaseColor", new Color(0.25f, 0.25f, 0.25f)); m.SetColor("_EmissionColor", Color.white);
                    m.EnableKeyword("_EMISSION");
                    var seat = Object.FindFirstObjectByType<KitchenSeat>();
                    if (seat)
                    {
                        cam.transform.SetPositionAndRotation(seat.eye, Quaternion.Euler(-seat.pitch * 0.4f, seat.yaw, 0));
                        cam.transform.LookAt(muk.screen.bounds.center);
                        cam.fieldOfView = 60f;
                        cam.Render();
                        Save(rt, tex, Path.Combine(dir, "13_laptop_from_seat.png"));
                    }
                    m.SetTexture("_BaseMap", b0); m.SetTexture("_EmissionMap", e0);
                    m.SetColor("_EmissionColor", c0); m.SetColor("_BaseColor", bc0);
                }
                pup.PoseArms(pup.restR.position, pup.restL.position);
                sc.targetTexture = null;
                Object.DestroyImmediate(stex);
                srt.Release();
            }

            cam.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(tex);
            rt.Release();
            foreach (var (t, r) in restore) t.localRotation = r;
            Debug.Log("[My Ana] Snapshots saved to " + dir);
        }

        static void Render(Camera cam, RenderTexture rt, Texture2D tex, Shot s, string dir)
        {
            cam.transform.position = s.pos;
            cam.transform.LookAt(s.look);
            cam.fieldOfView = s.fov;
            cam.Render();
            Save(rt, tex, Path.Combine(dir, s.name + ".png"));
        }

        static void Save(RenderTexture rt, Texture2D tex, string path)
        {
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }

        static System.Collections.Generic.IEnumerable<Transform> AllNamed(string name)
        {
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) yield return t;
        }

        static Transform Find(string path)
        {
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == path.Split('/')[1] && t.parent && t.parent.name == path.Split('/')[0]) return t;
            }
            return null;
        }
    }
}
