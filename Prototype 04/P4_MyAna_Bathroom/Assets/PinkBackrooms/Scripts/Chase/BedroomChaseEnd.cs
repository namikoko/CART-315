using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// You made it to your room. In order:
    /// 1. you come in through your door and shut it yourself; the chase music goes, the room comes back. a few seconds of quiet.
    /// 2. she bursts through the door.  3. she smashes the mirror.
    /// 4. in the broken mirror, the reflection is her. her costume falls away, piece by piece.
    /// 5. underneath is you: drained, in a hospital gown, the feeding tube taped to your face.
    /// 6. the bracelet on your wrist says "Ana". then it says nothing.
    /// 7. flatline. the bathroom floor, the shower running. then the bedroom again.
    public class BedroomChaseEnd : MonoBehaviour
    {
        [Header("Room")]
        public Transform door;                 // the door group (slab, panels, knob inside)
        public Renderer mirrorGlass;
        public Material crackMat;
        public Material shardMat;
        [Header("Her, and you")]
        public GameObject anaPrefab;
        public GameObject drainedPrefab;
        [Tooltip("Your own body (me_meshy) and its material: in the broken mirror it's your face on Ana's body, in her clothes.")]
        public GameObject meModel;
        [Tooltip("You, as Ana: her hair, bandage, headpiece, dress, your face (Meshy). Shown in the broken mirror.")]
        public GameObject meAsAnaPrefab;
        public Material meMat;
        public Texture2D bandBlank;
        [Header("Sound")]
        public AudioClip slam, burst, glassCrack, scream, sting, flatline, heartbeat, herStep;
        [Tooltip("Your fist hitting the glass")] public AudioClip punch;
        public string reflectionLayer = "Her Reflection";

        private BedroomDirector _d;
        private Transform _hinge;
        private Camera _cam;
        private AudioSource _src;
        private bool _closed;

        public IEnumerator Run(BedroomDirector d)
        {
            _d = d;
            _cam = d.interactor ? d.interactor.cam : Camera.main;
            _src = gameObject.AddComponent<AudioSource>(); _src.spatialBlend = 0f;
            if (d.mood) d.mood.enabled = false;
            int layer = LayerMask.NameToLayer(reflectionLayer);
            if (_cam && layer >= 0) _cam.cullingMask &= ~(1 << layer);
            MakeHinge();

            // 1. through the door, turned back toward it. still open. the music is still going: she's out there.
            Vector3 inside = door.position + door.forward * 0.85f;  inside.y = 0.05f;
            d.StandAt(inside, door.eulerAngles.y, 4f);   // through the pink door, straight into your room: your room in front of you
            SetDoor(-100f);
            Unfreeze();
            ChaseState.GrabCursor();
            if (d.hud && d.hud.fader) d.hud.fader.color = Color.black;
            yield return d.hud.Fade(Color.black, new Color(0, 0, 0, 0), 0.25f);
            var it = _hinge.gameObject.AddComponent<Interactable>();
            it.verb = "shut the door"; it.countsTowardMirror = false; it.lines = new string[0];
            var bc = _hinge.gameObject.AddComponent<BoxCollider>(); bc.isTrigger = true;
            bc.center = new Vector3(0.44f, 1.03f, 0.03f); bc.size = new Vector3(0.95f, 2.1f, 0.3f);
            it.onInteract.AddListener(() => _closed = true);
            d.hud.ShowLine("shut it. shut it.");
            // and there she is, at the far end of the corridor, running at you
            GameObject runner = null;
            if (anaPrefab)
            {
                runner = Instantiate(anaPrefab); runner.name = "Ana (running down the corridor)";
                var rc = runner.GetComponent<AnaChaser>(); if (rc) rc.enabled = false;
                foreach (var rd in runner.GetComponentsInChildren<Renderer>(true)) if (rd.name.StartsWith("Ana IV")) rd.enabled = false;
                Vector3 far = door.position - Flat(door.forward) * 20f; far.y = 0;
                runner.transform.SetPositionAndRotation(far, Quaternion.LookRotation(Flat(door.forward), Vector3.up));
                var runLight = new GameObject("Her Light").AddComponent<Light>();
                runLight.type = LightType.Point; runLight.color = new Color(1f, 0.4f, 0.55f); runLight.intensity = 1.2f; runLight.range = 3f;
                runLight.transform.SetParent(runner.transform, false); runLight.transform.localPosition = new Vector3(0, 1.8f, 0.6f);
            }
            float nextJerk = Time.time + 0.4f;
            Vector3 stopAt = door.position - Flat(door.forward) * 1.3f; stopAt.y = 0;
            while (!_closed)
            {
                // [E] anywhere near the door shuts it, even if you're not looking right at it
                if (EPressed() && Near(door.position, 2.6f)) _closed = true;
                // she comes in jerks, faster and faster
                if (runner && Time.time > nextJerk)
                {
                    nextJerk = Time.time + Random.Range(0.12f, 0.2f);
                    Vector3 to = stopAt - runner.transform.position; to.y = 0;
                    if (to.magnitude > 0.05f) runner.transform.position += to.normalized * Mathf.Min(to.magnitude, Random.Range(0.45f, 0.7f));
                    if (herStep) _src.PlayOneShot(herStep, 0.7f);
                }
                yield return null;
            }
            if (runner) Destroy(runner);
            it.enabled = false;
            for (float t = 0; t < 0.18f; t += Time.deltaTime) { SetDoor(Mathf.Lerp(-100f, 0f, t / 0.18f)); yield return null; }
            SetDoor(0f);
            if (slam) _src.PlayOneShot(slam, 1f);
            ChaseState.Active = false;
            var music = GameObject.Find("Chase Music");
            var ms = music ? music.GetComponent<AudioSource>() : null;
            float v0 = ms ? ms.volume : 0;
            for (float t = 0; t < 1.6f; t += Time.deltaTime) { if (ms) ms.volume = Mathf.Lerp(v0, 0, t / 1.6f); yield return null; }
            ChaseState.StopMusic();
            // quiet. just the room.
            // your room again: the affirmations from your little speaker, the drone, the show on the laptop. calm.
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (!a || !a.clip || a.name.StartsWith("Knocks") || a.name == "Heartbeat") continue;
                if (a.name.StartsWith("Affirmations")) { a.spatialBlend = 0f; a.volume = 0.55f; a.loop = true; }
                else if (a.name.StartsWith("Show")) { a.volume = 0.3f; }
                else if (!a.loop) continue;
                if (!a.isPlaying) a.Play();
            }
            yield return new WaitForSeconds(3f);

            // 2. she comes through the door, out of the dark hallway.
            foreach (var other in FindObjectsByType<Interactable>(FindObjectsSortMode.None)) if (other.gameObject != _hinge.gameObject) other.enabled = false;
            var ana = Instantiate(anaPrefab);
            ana.name = "Ana (bedroom)";
            var ch = ana.GetComponent<AnaChaser>(); if (ch) ch.enabled = false;
            foreach (var rd in ana.GetComponentsInChildren<Renderer>(true)) if (rd.name.StartsWith("Ana IV")) rd.enabled = false;
            Vector3 doorway = door.position + door.forward * 0.2f; doorway.y = 0;
            ana.transform.SetPositionAndRotation(doorway, Quaternion.LookRotation(Flat(door.forward), Vector3.up));
            d.FreezePlayer(true);
            if (burst) _src.PlayOneShot(burst, 1f);
            if (scream) _src.PlayOneShot(scream, 0.8f);
            // out of the dark hallway, through the door, in
            Vector3 outThere = doorway - Flat(door.forward) * 4f;   // running at you out of the corridor
            ana.transform.position = outThere;
            for (float t = 0; t < 0.12f; t += Time.deltaTime) { SetDoor(Mathf.Lerp(0f, -115f, t / 0.12f)); yield return null; }
            SetDoor(-115f);
            for (float t = 0; t < 0.45f; t += Time.deltaTime) { ana.transform.position = Vector3.Lerp(outThere, doorway, t / 0.45f); yield return null; }
            ana.transform.position = doorway;
            Flicker(true);
            // JUMP SCARE: she's in the doorway, the noise hits you
            yield return LookAt(ana.transform.position + Vector3.up * 1.4f, 0.08f);
            if (scream) { _src.PlayOneShot(scream, 1f); _src.PlayOneShot(scream, 1f); }
            if (sting) { _src.PlayOneShot(sting, 1f); _src.PlayOneShot(sting, 1f); }
            if (burst) _src.PlayOneShot(burst, 1f);
            if (glassCrack) _src.PlayOneShot(glassCrack, 0.6f);
            Shake(1f);
            if (d.hud) StartCoroutine(d.hud.Fade(new Color(0.7f, 0f, 0.05f, 0.6f), new Color(0.7f, 0f, 0.05f, 0f), 1f));
            yield return new WaitForSeconds(1f);

            // 3. get away from her: the mirror. try to get in.
            Unfreeze();
            ChaseState.GrabCursor();
            d.hud.ShowLine("the mirror. go through the mirror. [E]");
            var glow = new GameObject("Mirror Calls You").AddComponent<Light>();
            glow.type = LightType.Point; glow.color = new Color(1f, 0.55f, 0.75f); glow.range = 2.2f;
            glow.transform.position = mirrorGlass.transform.position - mirrorGlass.transform.forward * 0.35f;
            float nextShout = 0f;
            Vector3 glassC = mirrorGlass.transform.position;
            Vector3 glassN = -mirrorGlass.transform.forward;
            var mirrorIt = ChaseState.Ensure<Interactable>(mirrorGlass.gameObject);
            mirrorIt.enabled = true; mirrorIt.countsTowardMirror = false; mirrorIt.requiresMirrorAwake = false; mirrorIt.triggersEnding = false; mirrorIt.lines = new string[0];
            mirrorIt.onInteract.RemoveAllListeners();
            var mc = mirrorGlass.gameObject.GetComponent<BoxCollider>();
            if (!mc) { mc = mirrorGlass.gameObject.AddComponent<BoxCollider>(); }
            mc.isTrigger = true; mc.size = new Vector3(1f, 1f, 0.6f);
            _presses = 0;
            mirrorIt.verb = "go through the mirror";
            mirrorIt.onInteract.AddListener(() => { if (Time.time > _lastE) { _lastE = Time.time + 0.3f; _presses++; } });
            // she follows you in, slowly, in jerks
            float nextStep = Time.time + 0.6f;
            while (_presses < 1)
            {
                glow.intensity = 1.2f + Mathf.Sin(Time.time * 7f) * 1f;

                if (EPressed() && Near(glassC, 2.4f) && Time.time > _lastE) { _lastE = Time.time + 0.3f; _presses++; }
                if (Time.time > nextStep) { nextStep = Time.time + Random.Range(0.45f, 0.7f); StepToward(ana.transform); }
                yield return null;
            }
            // it won't let you in: you're at the glass, right in front of it
            d.FreezePlayer(true);
            {
                float fy = Quaternion.LookRotation(Flat(-glassN)).eulerAngles.y;
                Vector3 front = Flat(glassC + glassN * 0.5f); front.y = 0.05f;
                d.StandAt(front, fy, 0f);
                yield return LookAt(new Vector3(glassC.x, _cam.transform.position.y - 0.1f, glassC.z), 0.12f);
            }
            yield return Bump(glassC);
            d.hud.ShowLine("it won't let me in.");
            Unfreeze();
            ChaseState.GrabCursor();
            mirrorIt.verb = "punch it";
            nextShout = 0f;
            while (_presses < 2)
            {
                glow.intensity = 1.2f + Mathf.Sin(Time.time * 9f) * 1f;
                if (nextShout == 0f) { nextShout = 1f; d.hud.ShowLine("punch it. [E]"); }
                if (EPressed() && Near(glassC, 2.4f) && Time.time > _lastE) { _lastE = Time.time + 0.3f; _presses++; }
                if (Time.time > nextStep) { nextStep = Time.time + Random.Range(0.45f, 0.7f); StepToward(ana.transform); }
                yield return null;
            }
            mirrorIt.enabled = false;
            Destroy(glow.gameObject);

            // you punch it
            d.FreezePlayer(true);
            float yaw = Quaternion.LookRotation(Flat(-glassN)).eulerAngles.y;
            Vector3 stand = Flat(glassC + glassN * 0.5f); stand.y = 0.05f;
            d.StandAt(stand, yaw, 0f); d.SetLook(yaw, 4f);
            yield return Punch(glassC);
            if (punch) _src.PlayOneShot(punch, 1f);
            if (burst) _src.PlayOneShot(burst, 0.8f);
            if (glassCrack) { _src.PlayOneShot(glassCrack, 1f); _src.PlayOneShot(glassCrack, 0.7f); }
            if (sting) _src.PlayOneShot(sting, 0.7f);
            Crack();
            Shatter(glassC, glassN);
            Shake(0.4f);
            Destroy(ana);

            // 4. in the broken mirror: you are Ana
            var refl = ChaseState.Ensure<FakeReflection>(mirrorGlass.gameObject);
            refl.glass = mirrorGlass;
            var gl = mirrorGlass.transform.lossyScale;
            refl.size = new Vector2(Mathf.Abs(gl.x), Mathf.Abs(gl.y));
            refl.resolution = new Vector2Int(380, 420);
            refl.brightness = 1.1f;
            refl.flipVertical = false;
            refl.enabled = true;
            Vector3 feet = new Vector3(stand.x, 0f, stand.z);
            var her = Instantiate(meAsAnaPrefab ? meAsAnaPrefab : anaPrefab, feet, Quaternion.Euler(0, yaw, 0));
            her.name = "You (Ana, in the mirror)";
            var hc = her.GetComponent<AnaChaser>(); if (hc) hc.enabled = false;
            foreach (var rd in her.GetComponentsInChildren<Renderer>(true)) if (rd.name.StartsWith("Ana IV")) rd.enabled = false;
            SetLayer(her, layer);
            // her face where yours would be in the glass
            Transform head = null;
            foreach (var tr in her.GetComponentsInChildren<Transform>(true)) if (tr.name.EndsWith("Head") || tr.name == "headfront") { head = tr; if (tr.name.EndsWith("Head")) break; }
            if (head && _cam) her.transform.position += Vector3.up * (_cam.transform.position.y - 0.08f - head.position.y);
            // it's you: your face and hair, on her body, in her clothes
            if (!meAsAnaPrefab && meModel && head) FaceOn(her, layer);
            // light on her face so you see it's her
            var fl = new GameObject("Her Face Light").AddComponent<Light>();
            fl.type = LightType.Point; fl.color = new Color(1f, 0.75f, 0.82f); fl.intensity = 0.5f; fl.range = 1.0f;
            fl.transform.position = (head ? head.position : feet + Vector3.up * 1.5f) + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 0.25f + Vector3.up * 0.35f;
            yield return new WaitForSeconds(0.25f);
            if (scream) _src.PlayOneShot(scream, 0.6f);
            // look straight at her in the glass, and hold it
            for (float t = 0; t < 3.2f; t += Time.deltaTime)
            {
                if (_cam)
                {
                    Vector3 look = new Vector3(glassC.x, _cam.transform.position.y - 0.12f, glassC.z) - _cam.transform.position;
                    _cam.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
                }
                yield return null;
            }

            // 5. dead, on a table in the morgue. then your bed again.
            if (flatline) _src.PlayOneShot(flatline, 0.8f);
            yield return d.hud.Fade(new Color(0, 0, 0, 0), Color.black, 0.8f);
            yield return new WaitForSeconds(0.8f);
            ChaseState.Arrived = false;
            ChaseState.EndMorgue = true;
            if (Application.CanStreamedLevelBeLoaded("Hallway")) SceneManager.LoadScene("Hallway");
        }

        /// Ana, all of her (hair, bangs, headpiece, dress, tube), with your face in hers, and her bandage over your eye.
        private void FaceOn(GameObject her, int layer)
        {
            var me = Instantiate(meModel);
            foreach (var an in me.GetComponentsInChildren<Animation>(true)) an.enabled = false;
            foreach (var an in me.GetComponentsInChildren<Animator>(true)) an.enabled = false;
            if (!Frame(me, out var mH, out var mU, out var mF, out var mR, out float mSize)) { Destroy(me); return; }
            if (!Frame(her, out var aH, out var aU, out var aF, out var aR, out float aSize)) { Destroy(me); return; }
            float scale = aSize / Mathf.Max(0.01f, mSize);
            // your face: the front of your head, chin to eyebrows, no hair
            var myFace = Cut(me, mH, mU, mF, mR, mSize, -0.1f, 0.58f, -0.32f, 0.32f, 0.12f, out float myFront, out Vector2 myC);
            var herFront = Cut(her, aH, aU, aF, aR, aSize, -0.1f, 0.58f, -0.32f, 0.32f, 0.12f, out float herFrontZ, out Vector2 herC);
            // her bandage: over her left eye (your left too, in the glass)
            var band = Cut(her, aH, aU, aF, aR, aSize, 0.28f, 0.66f, -0.46f, -0.04f, 0.1f, out _);
            Destroy(me);
            if (herFront.mesh) Destroy(herFront.mesh);
            if (!myFace.mesh) return;
            var head = new GameObject("Your Face (on Ana)").transform;
            head.SetPositionAndRotation(aH, Quaternion.LookRotation(aF, aU));
            float push = herFrontZ - myFront * scale + 0.004f;
            var f = new GameObject("Face");
            // right over her face: centre on centre
            f.transform.SetParent(head, false); f.transform.localPosition = new Vector3(herC.x - myC.x * scale, herC.y - myC.y * scale, push); f.transform.localScale = Vector3.one * scale;
            f.AddComponent<MeshFilter>().sharedMesh = myFace.mesh;
            f.AddComponent<MeshRenderer>().sharedMaterial = meMat ? meMat : myFace.mat;
            if (band.mesh)
            {
                var b = new GameObject("Her Bandage");
                b.transform.SetParent(head, false); b.transform.localPosition = new Vector3(0, 0, push + 0.006f);
                b.AddComponent<MeshFilter>().sharedMesh = band.mesh;
                b.AddComponent<MeshRenderer>().sharedMaterial = band.mat;
            }
            SetLayer(head.gameObject, layer);
        }

        /// Where a body's head is, and which way is up / forward / right for it. size = head bone to the top of the head.
        private static bool Frame(GameObject body, out Vector3 head, out Vector3 up, out Vector3 fwd, out Vector3 right, out float size)
        {
            head = up = fwd = right = Vector3.zero; size = 0.2f;
            Transform hb = null, hp = null, hf = null, ht = null;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(":Head") || t.name == "Head") hb = t;
                else if (t.name.EndsWith(":Hips") || t.name == "Hips") hp = t;
                else if (t.name == "headfront") hf = t;
                else if (t.name.EndsWith("HeadTop_End")) ht = t;
            }
            if (!hb || !hp) return false;
            head = hb.position; up = (hb.position - hp.position).normalized;
            Vector3 f0 = hf ? hf.position - hb.position : body.transform.forward;
            fwd = Vector3.ProjectOnPlane(f0, up).normalized; if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.ProjectOnPlane(body.transform.forward, up).normalized;
            right = Vector3.Cross(up, fwd);
            size = ht ? Mathf.Max(0.08f, Vector3.Dot(ht.position - hb.position, up)) : 0.2f;
            return true;
        }

        /// The triangles of a body's skin inside a box in front of its head (in head-sizes), as a mesh in head space.
        private static (Mesh mesh, Material mat) Cut(GameObject body, Vector3 H, Vector3 U, Vector3 F, Vector3 R, float size,
            float up0, float up1, float r0, float r1, float front, out float maxFwd) => Cut(body, H, U, F, R, size, up0, up1, r0, r1, front, out maxFwd, out _);
        private static (Mesh mesh, Material mat) Cut(GameObject body, Vector3 H, Vector3 U, Vector3 F, Vector3 R, float size,
            float up0, float up1, float r0, float r1, float front, out float maxFwd, out Vector2 centre)
        {
            maxFwd = 0f; centre = Vector2.zero; Vector2 sum = Vector2.zero; int cn = 0;
            SkinnedMeshRenderer smr = null; int best = 0;
            foreach (var s in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh && !s.name.StartsWith("Lips") && !s.name.StartsWith("Ana IV") && s.sharedMesh.vertexCount > best) { smr = s; best = s.sharedMesh.vertexCount; }
            if (!smr) return (null, null);
            var baked = new Mesh(); smr.BakeMesh(baked, false);
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var v = baked.vertices; var uv = baked.uv; var tris = baked.triangles;
            var loc = new Vector3[v.Length]; var ok = new bool[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = m.MultiplyPoint3x4(v[i]) - H;
                var l = new Vector3(Vector3.Dot(w, R), Vector3.Dot(w, U), Vector3.Dot(w, F));
                loc[i] = l;
                float u = l.y / size, x = l.x / size, z = l.z / size;
                ok[i] = u > up0 && u < up1 && x > r0 && x < r1 && z > front;
            }
            {
                int okc = 0; Vector3 mn = Vector3.one * 99, mx = -Vector3.one * 99;
                for (int i = 0; i < loc.Length; i++) { if (ok[i]) okc++; mn = Vector3.Min(mn, loc[i] / size); mx = Vector3.Max(mx, loc[i] / size); }
            }
            var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nuv = new List<Vector2>(); var nt = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                if (!ok[a] || !ok[b] || !ok[c]) continue;
                foreach (var k in new[] { a, b, c })
                {
                    if (!map.TryGetValue(k, out int n)) { n = nv.Count; map[k] = n; nv.Add(loc[k]); nuv.Add(k < uv.Length ? uv[k] : Vector2.zero); if (loc[k].z > maxFwd) maxFwd = loc[k].z; sum += new Vector2(loc[k].x, loc[k].y); cn++; }
                    nt.Add(n);
                }
            }
            Object.Destroy(baked);
            if (cn > 0) centre = sum / cn;
            if (nt.Count == 0) return (null, null);
            var mesh = new Mesh { name = body.name + " cut" };
            if (nv.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(nv); mesh.SetUVs(0, nuv); mesh.SetTriangles(nt, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return (mesh, smr.sharedMaterial);
        }

        /// Your head on her: her own head (and the hair on it) shrinks to nothing; yours sits where hers was.
        private Transform YourHeadOn(Transform her, Transform herHead, int layer)
        {
            Vector3 herHeadPos = herHead.position;
            var box = new GameObject("You (your head, her body)").transform;
            box.SetPositionAndRotation(her.position, her.rotation);
            var me = Instantiate(meModel, box);
            me.transform.localPosition = Vector3.zero; me.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            foreach (var an in me.GetComponentsInChildren<Animation>(true)) an.enabled = false;
            foreach (var an in me.GetComponentsInChildren<Animator>(true)) an.enabled = false;
            var bones = me.GetComponentsInChildren<Transform>(true);
            Transform B(string n) { foreach (var t in bones) if (t.name == n || t.name.EndsWith(":" + n)) return t; return null; }
            Transform hb = B("Head"), hp = B("Hips"), hf = null, sp = B("Spine"), nk = B("Neck"), lu = B("LeftUpLeg"), ru = B("RightUpLeg");
            foreach (var t in bones) if (t.name == "headfront") hf = t;
            if (!hb || !hp) { Destroy(box.gameObject); return null; }
            // stand her up, facing the same way as Ana
            Vector3 up = hb.position - hp.position;
            me.transform.rotation = Quaternion.FromToRotation(up.normalized, box.up) * me.transform.rotation;
            if (hf) { Vector3 f = Vector3.ProjectOnPlane(hf.position - hb.position, box.up); if (f.sqrMagnitude > 1e-6f) me.transform.rotation = Quaternion.FromToRotation(f.normalized, box.forward) * me.transform.rotation; }
            if (meMat) foreach (var r in me.GetComponentsInChildren<Renderer>(true)) { if (r.name.StartsWith("Lips Blood")) { r.enabled = false; continue; } r.sharedMaterial = meMat; if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true; }
            // only your head: the rest of you folds away inside her
            if (sp && nk) { sp.localScale = Vector3.one * 0.001f; nk.localScale = Vector3.one * 1000f; }
            if (lu) lu.localScale = Vector3.one * 0.001f;
            if (ru) ru.localScale = Vector3.one * 0.001f;
            herHead.localScale = Vector3.one * 0.001f;
            // her hair ring and the hair on her neck go with it
            var herNeck = herHead.parent; if (herNeck && herNeck.name.EndsWith("Neck")) herNeck.localScale = Vector3.one * 0.001f;
            // your head where hers was
            box.position += herHeadPos - hb.position;
            SetLayer(box.gameObject, layer);
            return hb;
        }

        private bool _canMove;
        private void Update() { if (_canMove) ChaseState.KeepCursor(); }

        private float _lastE;
        private static bool EPressed() { var kb = UnityEngine.InputSystem.Keyboard.current; return kb != null && kb.eKey.wasPressedThisFrame; }
        private bool Near(Vector3 p, float r) { return _d && _d.player && Vector3.Distance(Flat(_d.player.position), Flat(p)) < r; }
        /// Everything that lets you walk and look and use things: on. (The room starts with you lying in bed, so these can start off.)
        private void Unfreeze()
        {
            _canMove = true;
            _d.FreezePlayer(false);
            if (_d.interactor) { _d.interactor.enabled = true; _d.interactor.inputEnabled = true; }
            foreach (var mb in _d.player.GetComponents<MonoBehaviour>())
                if (mb.GetType().Namespace == "Cart315.FirstPerson") mb.enabled = true;
            var cc = _d.player.GetComponent<CharacterController>(); if (cc) cc.enabled = true;
            ChaseState.GrabCursor();
        }

        private void StepToward(Transform ana)
        {
            Vector3 to = Flat(_cam.transform.position) - Flat(ana.position);
            if (to.magnitude < 1.1f) return;   // she stops just behind you
            ana.position += to.normalized * 0.3f;
            ana.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            if (herStep) _src.PlayOneShot(herStep, 0.6f);
        }

        private IEnumerator Bump(Vector3 glassC)
        {
            Vector3 p0 = _cam.transform.localPosition;
            Vector3 fwd = _cam.transform.InverseTransformDirection(_cam.transform.forward);
            for (float t = 0; t < 0.12f; t += Time.deltaTime) { _cam.transform.localPosition = p0 + Vector3.forward * 0.18f * (t / 0.12f); yield return null; }
            if (burst) _src.PlayOneShot(burst, 0.5f);
            Shake(0.2f);
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { _cam.transform.localPosition = p0 + Vector3.forward * 0.18f * (1 - t / 0.25f); yield return null; }
            _cam.transform.localPosition = p0;
        }

        private IEnumerator Punch(Vector3 glassC)
        {
            Vector3 p0 = _cam.transform.localPosition;
            for (float t = 0; t < 0.18f; t += Time.deltaTime) { _cam.transform.localPosition = p0 - Vector3.forward * 0.06f * (t / 0.18f); yield return null; }
            for (float t = 0; t < 0.06f; t += Time.deltaTime) { _cam.transform.localPosition = p0 + Vector3.forward * 0.2f * (t / 0.06f); yield return null; }
            _cam.transform.localPosition = p0;
        }

        /// What's behind your door: the dark hallway, not a wall. (A dark opening inside the frame, lit pink from beyond.)
        private void MakeBeyond()
        {
            if (_beyond) return;
            _beyond = true;
            // the wall behind the door: cut a doorway out of it
            Vector3 dc = door.position;                 // door bottom centre, on the wall's inner face
            Vector3 right = door.right, back = -door.forward;
            const float holeW = 0.92f, holeH = 2.08f;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r) continue;
                // the skirting and the rail run right across the doorway: cut them there too
                if (r.name.StartsWith("Trim S"))
                {
                    var tb = r.bounds;
                    if (tb.min.y < 2.08f && tb.max.x > dc.x - 0.46f && tb.min.x < dc.x + 0.46f)
                    {
                        foreach (var (a0, a1) in new[] { (tb.min.x, dc.x - 0.53f), (dc.x + 0.53f, tb.max.x) })
                        {
                            if (a1 - a0 < 0.01f) continue;
                            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
                            g.name = r.name + " cut"; g.transform.position = new Vector3((a0 + a1) / 2, tb.center.y, tb.center.z);
                            g.transform.localScale = new Vector3(a1 - a0, tb.size.y, tb.size.z);
                            g.GetComponent<Renderer>().sharedMaterial = r.sharedMaterial;
                        }
                        r.gameObject.SetActive(false);
                    }
                    continue;
                }
                if (!r.name.StartsWith("Wall South")) continue;
                var t = r.transform;
                var b = r.bounds;
                // wall pieces span x; door is inside that span
                float x0 = b.min.x, x1 = b.max.x, y0 = b.min.y, y1 = b.max.y;
                float hx0 = dc.x - holeW / 2, hx1 = dc.x + holeW / 2;
                if (hx1 < x0 || hx0 > x1) continue;
                var mat = r.sharedMaterial;
                Vector2 sc = mat ? mat.GetTextureScale("_BaseMap") : Vector2.one;
                float W0 = x1 - x0, H0 = y1 - y0;
                void Piece(string n, float a0, float a1, float b0, float b1)
                {
                    if (a1 - a0 < 0.01f || b1 - b0 < 0.01f) return;
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.name = r.name + " " + n;
                    g.transform.position = new Vector3((a0 + a1) / 2, (b0 + b1) / 2, b.center.z);
                    g.transform.localScale = new Vector3(a1 - a0, b1 - b0, b.size.z);
                    // same wallpaper, same size pattern as the wall it came from (not stretched into a plain frame)
                    var m = new Material(mat);
                    m.SetTextureScale("_BaseMap", new Vector2(sc.x * (a1 - a0) / W0, sc.y * (b1 - b0) / H0));
                    m.SetTextureOffset("_BaseMap", new Vector2(sc.x * (a0 - x0) / W0, sc.y * (b0 - y0) / H0));
                    g.GetComponent<Renderer>().sharedMaterial = m;
                }
                Piece("L", x0, hx0, y0, y1);
                Piece("R", hx1, x1, y0, y1);
                Piece("Top", hx0, hx1, Mathf.Max(y0, holeH), y1);
                r.gameObject.SetActive(false);
            }
            // the dark hallway out there
            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            dark.SetColor("_BaseColor", new Color(0.16f, 0.1f, 0.12f));
            dark.SetFloat("_Smoothness", 0.1f);
            var hall = new GameObject("Dark Hallway (behind your door)").transform;
            hall.position = dc; hall.rotation = Quaternion.LookRotation(back, Vector3.up);
            void Part(string n, Vector3 c, Vector3 sz)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = n; g.transform.SetParent(hall, false);
                g.transform.localPosition = c; g.transform.localScale = sz;
                g.GetComponent<Renderer>().sharedMaterial = dark;
            }
            const float len = 7f, w = 1.5f, h = 2.5f;
            Part("Floor", new Vector3(0, -0.05f, len / 2), new Vector3(w, 0.1f, len + 0.4f));
            Part("Ceiling", new Vector3(0, h + 0.05f, len / 2), new Vector3(w, 0.1f, len + 0.4f));
            Part("Wall L", new Vector3(-w / 2 - 0.05f, h / 2, len / 2), new Vector3(0.1f, h, len + 0.4f));
            Part("Wall R", new Vector3(w / 2 + 0.05f, h / 2, len / 2), new Vector3(0.1f, h, len + 0.4f));
            Part("End", new Vector3(0, h / 2, len + 0.2f), new Vector3(w, h, 0.1f));
            var black = new Material(Shader.Find("Universal Render Pipeline/Unlit")); black.SetColor("_BaseColor", Color.black);
            var endq = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(endq.GetComponent<Collider>());
            endq.transform.SetParent(hall, false); endq.transform.localPosition = new Vector3(0, h / 2, len + 0.14f);
            endq.transform.localScale = new Vector3(w, h, 1); endq.GetComponent<Renderer>().sharedMaterial = black;
            foreach (var z in new[] { 1.8f, 4.8f })
            {
                var l = new GameObject("Hallway Light").AddComponent<Light>();
                l.transform.SetParent(hall, false); l.transform.localPosition = new Vector3(0, h - 0.25f, z);
                l.type = LightType.Point; l.color = new Color(1f, 0.35f, 0.55f); l.intensity = 0.9f; l.range = 3.2f;
                var f = l.gameObject.AddComponent<FlickerLight>(); f.lights = new[] { l }; f.mode = FlickerLight.Mode.Flicker; f.eventRate = 0.7f;
            }
        }
        private bool _beyond;

        /// Debug: shut the door without pressing [E].
        public void DebugClose() { _closed = true; }
        public void DebugPress() { _presses++; }
        private int _presses;

        // ---------------------------------------------------------------- the door
        private void MakeHinge()
        {
            if (_hinge) return;
            // hinge on the left edge of the slab; everything that swings goes on it
            _hinge = new GameObject("Door Hinge").transform;
            _hinge.SetParent(door, false);
            _hinge.localPosition = new Vector3(-0.44f, 0, 0);
            var move = new List<Transform>();
            foreach (Transform c in door)
                if (c != _hinge && (c.name == "Door Slab" || c.name == "Panel" || c.name == "Knob")) move.Add(c);
            foreach (var c in move) c.SetParent(_hinge, true);
            foreach (var it in door.GetComponents<Interactable>()) it.enabled = false;
            foreach (var bc in door.GetComponents<Collider>()) bc.enabled = false;
        }
        private void SetDoor(float a) { if (_hinge) _hinge.localRotation = Quaternion.Euler(0, a, 0); }

        // ---------------------------------------------------------------- the look
        private IEnumerator LookAt(Vector3 target, float time)
        {
            Vector3 to = target - _cam.transform.position;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            Vector2 l0 = _d.GetLook();
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / time);
                _d.SetLook(l0.x + Mathf.DeltaAngle(l0.x, yaw) * k, Mathf.Lerp(l0.y, pitch, k));
                yield return null;
            }
            _d.SetLook(yaw, pitch);
        }

        private void Shake(float time) { StartCoroutine(ShakeCo(time)); }
        private IEnumerator ShakeCo(float time)
        {
            Vector3 p0 = _cam.transform.localPosition;
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                _cam.transform.localPosition = p0 + Random.insideUnitSphere * 0.02f * (1 - t / time);
                yield return null;
            }
            _cam.transform.localPosition = p0;
        }

        // ---------------------------------------------------------------- the lights
        private readonly Dictionary<Light, float> _lights = new Dictionary<Light, float>();
        private void SetLights(bool on, float level = 1f)
        {
            if (_lights.Count == 0) foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) _lights[l] = l.intensity;
            foreach (var kv in _lights) if (kv.Key) { kv.Key.enabled = on; kv.Key.intensity = kv.Value * level; }
        }
        private void Flicker(bool on)
        {
            foreach (var f in FindObjectsByType<FlickerLight>(FindObjectsSortMode.None))
            {
                f.SetMode(on ? FlickerLight.Mode.Flicker : FlickerLight.Mode.Off);
                if (on) f.eventRate = 6f;
            }
        }

        // ---------------------------------------------------------------- the glass
        private void Crack()
        {
            if (!crackMat || !mirrorGlass) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Mirror Cracks";
            q.transform.SetParent(mirrorGlass.transform.parent, false);
            q.transform.localPosition = mirrorGlass.transform.localPosition + mirrorGlass.transform.localRotation * new Vector3(0, 0, -0.004f);
            q.transform.localRotation = mirrorGlass.transform.localRotation;
            q.transform.localScale = mirrorGlass.transform.localScale;
            q.GetComponent<Renderer>().sharedMaterial = crackMat;
        }
        private void Shatter(Vector3 c, Vector3 n)
        {
            for (int i = 0; i < 14; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(s.GetComponent<Collider>());
                s.transform.position = c + n * 0.02f + mirrorGlass.transform.right * Random.Range(-0.3f, 0.3f) + Vector3.up * Random.Range(-0.3f, 0.3f);
                s.transform.rotation = Random.rotation;
                s.transform.localScale = new Vector3(Random.Range(0.03f, 0.1f), Random.Range(0.04f, 0.14f), 1f);
                if (shardMat) s.GetComponent<Renderer>().sharedMaterial = shardMat;
                var rb = s.AddComponent<Rigidbody>();
                rb.linearVelocity = n * Random.Range(0.5f, 1.8f) + Vector3.up * Random.Range(0f, 1f);
                rb.angularVelocity = Random.insideUnitSphere * 10f;
                s.AddComponent<BoxCollider>().size = new Vector3(1, 1, 0.05f);
            }
        }

        // ---------------------------------------------------------------- her costume, in pieces
        /// Freeze her as she is, cut the mesh into chunks (height bands, left and right, front and back), each its own object.
        private List<GameObject> Break(GameObject her, int layer)
        {
            var list = new List<GameObject>();
            foreach (var smr in her.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var baked = new Mesh(); smr.BakeMesh(baked, true);
                var v = baked.vertices; var uv = baked.uv; var nr = baked.normals;
                var mats = smr.sharedMaterials;
                var tf = smr.transform;
                // bucket each triangle by its centre
                var buckets = new Dictionary<int, List<int>[]>();
                Bounds b = baked.bounds;
                for (int sm = 0; sm < baked.subMeshCount; sm++)
                {
                    var tris = baked.GetTriangles(sm);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 c = (v[tris[i]] + v[tris[i + 1]] + v[tris[i + 2]]) / 3f;
                        Vector3 w = tf.TransformPoint(c);
                        Vector3 l = her.transform.InverseTransformPoint(w);
                        int band = Mathf.Clamp((int)(l.y / 0.2f), 0, 12);
                        int side = l.x < -0.08f ? 0 : (l.x > 0.08f ? 2 : 1);
                        int front = l.z > 0f ? 1 : 0;
                        int key = band * 100 + side * 10 + front;
                        if (!buckets.TryGetValue(key, out var arr)) { arr = new List<int>[baked.subMeshCount]; for (int k = 0; k < arr.Length; k++) arr[k] = new List<int>(); buckets[key] = arr; }
                        arr[sm].Add(tris[i]); arr[sm].Add(tris[i + 1]); arr[sm].Add(tris[i + 2]);
                    }
                }
                foreach (var kv in buckets)
                {
                    // compact the vertices this chunk uses
                    var map = new Dictionary<int, int>();
                    var nv = new List<Vector3>(); var nuv = new List<Vector2>(); var nn = new List<Vector3>();
                    var subs = new List<int>[kv.Value.Length];
                    for (int sm = 0; sm < kv.Value.Length; sm++)
                    {
                        subs[sm] = new List<int>();
                        foreach (var idx in kv.Value[sm])
                        {
                            if (!map.TryGetValue(idx, out int ni)) { ni = nv.Count; map[idx] = ni; nv.Add(v[idx]); if (uv.Length > 0) nuv.Add(uv[idx]); if (nr.Length > 0) nn.Add(nr[idx]); }
                            subs[sm].Add(ni);
                        }
                    }
                    if (nv.Count == 0) continue;
                    var m = new Mesh(); m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    m.SetVertices(nv); if (nuv.Count == nv.Count) m.SetUVs(0, nuv); if (nn.Count == nv.Count) m.SetNormals(nn);
                    m.subMeshCount = subs.Length;
                    for (int sm = 0; sm < subs.Length; sm++) m.SetTriangles(subs[sm], sm);
                    m.RecalculateBounds();
                    var go = new GameObject("Piece of her");
                    go.layer = layer;
                    go.transform.SetPositionAndRotation(tf.position, tf.rotation);
                    go.transform.localScale = Vector3.one;
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    // pivot at its own middle so it tumbles about itself
                    var piv = new GameObject("Piece").transform; piv.gameObject.layer = layer;
                    piv.position = go.GetComponent<Renderer>().bounds.center;
                    go.transform.SetParent(piv, true);
                    list.Add(piv.gameObject);
                }
            }
            // her other bits (tape, tube, tags) go too
            foreach (var mr in her.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!mr.enabled || mr.name.StartsWith("Ana IV")) continue;
                var copy = Instantiate(mr.gameObject, mr.transform.position, mr.transform.rotation);
                copy.transform.localScale = mr.transform.lossyScale;
                foreach (Transform c in copy.transform) Destroy(c.gameObject);
                SetLayer(copy, layer);
                list.Add(copy);
            }
            return list;
        }

        private static void Reach(Transform arm, Transform fore, Transform hand, Transform tip, Vector3 goal)
        {
            if (!arm || !fore || !hand || !tip) return;
            var chain = new[] { hand, fore, arm };
            for (int it = 0; it < 8; it++)
                foreach (var j in chain)
                {
                    Vector3 a = tip.position - j.position, b = goal - j.position;
                    if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) continue;
                    j.rotation = Quaternion.FromToRotation(a, b) * j.rotation;
                }
        }

        private static void SetLayer(GameObject g, int layer)
        {
            if (layer < 0) return;
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
        private static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
