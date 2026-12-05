using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// The long way to your room, after the kitchen. In order:
    /// the kitchen going on and on (food everywhere, falling on you, wet chewing) -> the Ozempic room (pens, boxes, scales in the way)
    /// -> the screens (thin girls on red carpets, the affirmations over the music) -> the ward (beds everywhere, girls being fed, they get up)
    /// -> the morgue (lift the sheets: one of them is you) -> your door.
    /// Also: the end of the game, lying dead on a morgue table, before it starts again in your bed.
    public class ChaseRoute : MonoBehaviour
    {
        public HUD hud;
        public Transform player;
        public GameObject anaPrefab, drainedPrefab;
        [Tooltip("You, dead: barefoot, the gown (Meshy). Lies under the sheet at the end.")]
        public GameObject deadPrefab;
        [Tooltip("The girls in the ward and the morgue. Ana is only the one behind you.")]
        public GameObject[] patientPrefabs = new GameObject[0];
        [Header("Where things are (z)")]
        public float kitchenEnd = 22f, ozempicEnd = 38f, screensEnd = 52f, wardEnd = 70f, endZ = 86f;
        public Transform pushWall;
        public Transform doorHinge;
        public Light doorLight;
        public Transform[] girlSpots = new Transform[0];
        public MorgueBody[] bodies = new MorgueBody[0];
        public GameObject[] fallingFood = new GameObject[0];
        public AudioSource affirmations;
        public Transform deadEye;           // the morgue table you end on
        public GameObject deadSheet;
        [Header("Sound")]
        public AudioClip chaseMusic, grab, scream, sting, heartbeat, herStep, earRing, breath, doorOpen, slam, splat, sheetLift, morgueHum;
        public AudioClip[] whispers = new AudioClip[0];
        public AudioClip[] chews = new AudioClip[0];
        public float runSpeed = 3.4f;
        [Tooltip("For testing: Play starts right in front of your bedroom door. Untick for the whole corridor.")]
        public bool startAtBedroomDoor = false;
        [Tooltip("z of the things across the whole way you have to jump over")]
        public float[] jumpAt = new float[0];
        private int _jumpShown;

        private AnaChaser _ana;
        private readonly List<(Transform t, float z, bool up)> _girls = new List<(Transform, float, bool)>();
        private CharacterController _cc;
        private AudioSource _src;
        private float _maxZ, _speed, _nextFood, _nextChew;
        private Vector3 _last;
        private bool _leaving, _doorOpen, _found, _inMorgue;
        private int _uncovered;

        private IEnumerator Start()
        {
            _src = gameObject.AddComponent<AudioSource>(); _src.spatialBlend = 0f;
            if (ChaseState.EndMorgue) { yield return Dead(); yield break; }
            if (!ChaseState.Active) ChaseState.Active = true;
            _cc = player.GetComponent<CharacterController>();
            bool test = startAtBedroomDoor;
            ChaseState.RestartScene = test ? "Hallway" : "Kitchen";
            if (test)
            {
                // right in front of your door, she's behind you
                if (_cc) _cc.enabled = false;
                player.position = new Vector3(0, 0.05f, endZ - 4f); player.rotation = Quaternion.identity;
                if (_cc) _cc.enabled = true;
                _found = true;
            }
            SetRunSpeed(runSpeed);
            // you can jump over the low stuff (Space)
            if (player && player.GetComponent("FPJumping") is Behaviour jump) jump.enabled = true;
            ChaseState.GrabCursor();
            var fx = gameObject.AddComponent<ChaseFX>();
            fx.player = player; fx.heartbeat = heartbeat; fx.herStep = herStep; fx.earRing = earRing; fx.breath = breath;
            fx.whisper = whispers.Length > 0 ? whispers[0] : null;
            _maxZ = player.position.z; _last = player.position;
            ChaseState.Music(chaseMusic);
            if (anaPrefab)
            {
                var a = Instantiate(anaPrefab); a.name = "Ana (chasing)";
                _ana = ChaseState.Ensure<AnaChaser>(a);
                _ana.player = player;
                _ana.lead = Mathf.Max(3f, 5f - ChaseState.Caught * 0.5f);
                if (test) { _ana.lead = 9f; _ana.closeSpeed = 0.7f; }   // testing at your door: she's chasing you, far enough back to get the door open
                var me = _ana.transform; _ana.onCatch = () => StartCoroutine(Caught(me));
                Vector3 from = player.position - Vector3.forward * _ana.lead; from.y = 0;
                _ana.Seed(from);
            }
            // the girls in the ward: more of them every time she's caught you
            int n = girlSpots.Length;   // every bed has a girl in it
            if (test) n = 0;   // the ward is behind you
            for (int i = 0; i < n && anaPrefab; i++)
            {
                var spot = girlSpots[i]; if (!spot) continue;
                var proto = patientPrefabs.Length > 0 ? patientPrefabs[i % patientPrefabs.Length] : anaPrefab;
                var g = Instantiate(proto); g.name = "Girl in bed " + i;
                var c = g.GetComponent<AnaChaser>(); if (c) c.enabled = false;
                foreach (var rd in g.GetComponentsInChildren<Renderer>(true)) if (rd.name.StartsWith("Ana IV")) rd.enabled = false;
                g.transform.SetPositionAndRotation(spot.position, spot.rotation * Quaternion.Euler(-90f, 0, 0));
                _girls.Add((g.transform, spot.position.z, false));
            }
            foreach (var b in bodies) if (b) b.route = this;
            foreach (var f in fallingFood) if (f) f.SetActive(false);
            if (affirmations) { affirmations.volume = 0f; affirmations.Play(); }
            if (hud) { hud.SetPrompt(""); yield return hud.Fade(Color.black, new Color(0, 0, 0, 0), 0.35f); }
            _nextFood = Time.time + 1.5f;
        }

        private void Update()
        {
            if (ChaseState.EndMorgue || !player || _leaving) return;
            ChaseState.KeepCursor();
            Vector3 p = player.position;
            float moved = Vector3.Distance(Flat(p), Flat(_last));
            _speed = Mathf.Lerp(_speed, moved / Mathf.Max(Time.deltaTime, 1e-4f), Time.deltaTime * 6f);
            _last = p;
            _maxZ = Mathf.Max(_maxZ, p.z);
            if (pushWall) pushWall.position = new Vector3(pushWall.position.x, pushWall.position.y, _maxZ - 1.2f);
            if (_cc && _cc.enabled && _speed < 0.8f && !_inMorgue) _cc.Move(Vector3.forward * 0.6f * Time.deltaTime);

            // the kitchen: food coming down on you, and the chewing never stops
            if (p.z < kitchenEnd)
            {
                if (Time.time > _nextFood && fallingFood.Length > 0) { _nextFood = Time.time + Random.Range(1.0f, 2.2f); StartCoroutine(Fall()); }
                if (Time.time > _nextChew && chews.Length > 0)
                {
                    _nextChew = Time.time + Random.Range(0.6f, 1.6f);
                    var c = chews[Random.Range(0, chews.Length)];
                    if (c) AudioSource.PlayClipAtPoint(c, p + new Vector3(Random.Range(-2f, 2f), 1.2f, Random.Range(-1f, 4f)), 0.9f);
                }
            }
            // the screens: the affirmations over the music
            if (affirmations)
            {
                float on = (p.z > ozempicEnd - 2f && p.z < screensEnd + 2f) ? 1f : 0f;
                affirmations.volume = Mathf.MoveTowards(affirmations.volume, on * 0.9f, Time.deltaTime * 0.8f);
            }
            // the ward: they sit up as you get near, and come after you
            for (int i = 0; i < _girls.Count; i++)
                if (!_girls[i].up && _girls[i].t && p.z > _girls[i].z - 3.5f)
                {
                    _girls[i] = (_girls[i].t, _girls[i].z, true);
                    StartCoroutine(GetUp(_girls[i].t, i));
                }
            // the morgue: they wait at the door while you look. once you've found yourself, run.
            bool morgue = p.z > wardEnd;
            if (morgue != _inMorgue)
            {
                _inMorgue = morgue;
                if (morgue && hud) hud.ShowLine("lift the sheets.");
            }
            foreach (var c in FindObjectsByType<AnaChaser>(FindObjectsSortMode.None)) c.hold = _inMorgue && !_found;
            if (doorLight) doorLight.intensity = p.z > wardEnd ? 1.5f + Mathf.Sin(Time.time * 6f) * 0.6f : 0.4f;
            // your door: [E] to open it (looking at it, or anywhere right in front of it)
            if (!_doorOpen && p.z > endZ - 2.6f)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame) OpenTheDoor();
                if (!_doorHint) { _doorHint = true; if (hud) hud.ShowLine("your room. open it."); }
            }
            // the low things across the way: jump
            for (int j = 0; j < jumpAt.Length; j++)
                if (j == 0 && (_jumpShown & (1 << j)) == 0 && p.z > jumpAt[j] - 2.8f && p.z < jumpAt[j])   // only the first time
                {
                    _jumpShown |= 1 << j;
                    if (hud) hud.Shout("JUMP  [SPACE]", 1.2f);
                }
            if (_doorOpen && p.z > endZ - 0.5f) StartCoroutine(GoIn());
        }

        // ---------------------------------------------------------------- the kitchen
        private IEnumerator Fall()
        {
            var proto = fallingFood[Random.Range(0, fallingFood.Length)];
            if (!proto) yield break;
            var f = Instantiate(proto); f.SetActive(true);
            Vector3 target = Flat(player.position) + player.forward * Random.Range(0.3f, 2.2f) + Vector3.right * Random.Range(-0.6f, 0.6f);
            f.transform.position = target + Vector3.up * 2.7f;
            f.transform.rotation = Random.rotation;
            float v = 0; bool hitYou = false;
            while (f.transform.position.y > 0.05f)
            {
                v += 9.8f * Time.deltaTime;
                f.transform.position += Vector3.down * v * Time.deltaTime;
                f.transform.Rotate(Random.insideUnitSphere * 300f * Time.deltaTime);
                if (!hitYou && Vector3.Distance(f.transform.position, player.position + Vector3.up * 1.6f) < 0.6f)
                {
                    hitYou = true;
                    if (splat) _src.PlayOneShot(splat, 1f);
                    if (hud) StartCoroutine(hud.Fade(new Color(0.45f, 0.28f, 0.12f, 0.75f), new Color(0.45f, 0.28f, 0.12f, 0f), 0.7f));
                }
                yield return null;
            }
            if (splat && !hitYou) AudioSource.PlayClipAtPoint(splat, f.transform.position, 0.7f);
            f.transform.position = new Vector3(f.transform.position.x, 0.03f, f.transform.position.z);
        }

        // ---------------------------------------------------------------- the ward
        private IEnumerator GetUp(Transform g, int i)
        {
            if (!g || _leaving) yield break;
            // you can't miss it: the light over her bed goes red, she screams, the screen jolts
            var red = new GameObject("Her Bed Light").AddComponent<Light>();
            red.type = LightType.Point; red.color = new Color(1f, 0.08f, 0.15f); red.range = 4.5f; red.intensity = 4f;
            red.transform.position = g.position + Vector3.up * 1.6f;
            if (scream) AudioSource.PlayClipAtPoint(scream, g.position + Vector3.up, 1f);
            if (sting) _src.PlayOneShot(sting, 0.8f);
            StartCoroutine(Jolt(0.35f));
            if (hud) StartCoroutine(hud.Fade(new Color(0.6f, 0f, 0.05f, 0.45f), new Color(0.6f, 0f, 0.05f, 0f), 0.4f));
            StartCoroutine(RedFlicker(red));
            Quaternion lying = g.rotation;
            Vector3 p0 = g.position;
            Vector3 stand = Flat(p0) + Vector3.forward * -0.4f;
            Quaternion upright = Quaternion.LookRotation(Flat(player.position - stand).normalized, Vector3.up);
            for (int k = 1; k <= 4; k++)
            {
                float f = k / 4f;
                g.rotation = Quaternion.Slerp(lying, upright, f);
                g.position = Vector3.Lerp(p0, stand, f * f);
                if (herStep) AudioSource.PlayClipAtPoint(herStep, g.position, 0.9f);
                yield return new WaitForSeconds(0.07f);
            }
            var c = ChaseState.Ensure<AnaChaser>(g.gameObject);
            c.player = player;
            c.lead = 3.5f + i * 0.6f;
            c.grace = 0f;
            c.onCatch = () => StartCoroutine(Caught(g));
            c.enabled = true;
            c.Seed(Flat(g.position));
        }

        private IEnumerator RedFlicker(Light l)
        {
            for (float t = 0; t < 2.5f && l; t += Time.deltaTime) { l.intensity = Random.value < 0.75f ? 4f : 0.3f; yield return new WaitForSeconds(0.05f); }
            for (float t = 0; t < 1f && l; t += Time.deltaTime) { l.intensity = Mathf.Lerp(4f, 1.2f, t); yield return null; }
        }
        private IEnumerator Jolt(float time)
        {
            var cam = Camera.main ? Camera.main.transform : null; if (!cam) yield break;
            Vector3 p0 = cam.localPosition;
            for (float t = 0; t < time; t += Time.deltaTime) { cam.localPosition = p0 + Random.insideUnitSphere * 0.05f * (1 - t / time); yield return null; }
            cam.localPosition = p0;
        }

        // ---------------------------------------------------------------- the morgue
        public void Uncover(MorgueBody b)
        {
            if (b.done) return;
            b.done = true;
            _uncovered++;
            int left = 0; foreach (var x in bodies) if (x && !x.done) left++;
            bool you = !_found && (_uncovered >= 3 || left == 0);
            StartCoroutine(Lift(b, you));
        }

        private IEnumerator Lift(MorgueBody b, bool you)
        {
            if (sheetLift) _src.PlayOneShot(sheetLift, 0.9f);
            // what's under it
            var prefab = you ? drainedPrefab : (patientPrefabs.Length > 0 ? patientPrefabs[Random.Range(0, patientPrefabs.Length)] : anaPrefab);
            if (prefab && b.anchor)
            {
                if (b.shape) b.shape.SetActive(false);
                var body = Instantiate(prefab, b.anchor.position, b.anchor.rotation * Quaternion.Euler(-90f, 0, 0));
                var c = body.GetComponent<AnaChaser>(); if (c) Destroy(c);
                foreach (var rd in body.GetComponentsInChildren<Renderer>(true))
                {
                    if (rd.name.StartsWith("Ana IV")) rd.enabled = false;
                    rd.gameObject.layer = 0;
                }
                foreach (var an in body.GetComponentsInChildren<Animation>(true)) an.enabled = false;
            }
            // the sheet slides off
            if (b.sheet)
            {
                Vector3 s0 = b.sheet.position; Quaternion r0 = b.sheet.rotation;
                Vector3 s1 = s0 + b.sheet.right * 0.7f - Vector3.up * 0.55f;
                for (float t = 0; t < 0.45f; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0, 1, t / 0.45f);
                    b.sheet.position = Vector3.Lerp(s0, s1, k);
                    b.sheet.rotation = Quaternion.Slerp(r0, r0 * Quaternion.Euler(0, 0, -70f), k);
                    yield return null;
                }
            }
            var it = b.GetComponent<Interactable>(); if (it) it.enabled = false;
            if (!you) { if (hud) hud.ShowLine(Random.value < 0.5f ? "not her." : "not this one."); yield break; }
            _found = true;
            if (sting) _src.PlayOneShot(sting, 0.9f);
            if (hud) hud.ShowLine("...that's me.");
            yield return new WaitForSeconds(1.4f);
            if (hud) hud.ShowLine("RUN.");
        }

        private bool _doorHint;
        /// [E] on your door.
        public void OpenTheDoor() { if (!_doorOpen && !_leaving) StartCoroutine(OpenDoor()); }

        private IEnumerator OpenDoor()
        {
            _doorOpen = true;
            if (doorHinge && doorHinge.parent) foreach (var it in doorHinge.parent.GetComponentsInChildren<Interactable>(true)) it.enabled = false;
            if (hud) hud.SetPrompt("");
            if (doorOpen) _src.PlayOneShot(doorOpen, 0.9f);
            for (float t = 0; t < 0.35f && doorHinge; t += Time.deltaTime)
            {
                doorHinge.localRotation = Quaternion.Euler(0, Mathf.Lerp(0, -100f, Mathf.SmoothStep(0, 1, t / 0.35f)), 0);
                yield return null;
            }
            if (doorHinge) doorHinge.localRotation = Quaternion.Euler(0, -100f, 0);
            // straight into your room
            yield return new WaitForSeconds(0.15f);
            if (!_leaving) StartCoroutine(GoIn());
        }

        private IEnumerator GoIn()
        {
            _leaving = true;
            foreach (var c in FindObjectsByType<AnaChaser>(FindObjectsSortMode.None)) c.enabled = false;
            if (hud) yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 0.2f);
            ChaseState.Arrived = true;      // the music keeps going until you shut your door
            if (Application.CanStreamedLevelBeLoaded("Bedroom")) SceneManager.LoadScene("Bedroom");
        }

        private IEnumerator Caught(Transform who)
        {
            if (_leaving) yield break;
            _leaving = true;
            foreach (var c in FindObjectsByType<AnaChaser>(FindObjectsSortMode.None)) if (c.transform != who) c.enabled = false;
            if (player && player.GetComponent("FPController") is Behaviour fp) fp.enabled = false;
            yield return ChaseCaught.Run(hud, whispers, grab, scream, sting, who, Camera.main);
        }

        // ---------------------------------------------------------------- the end: dead, on a table
        private IEnumerator Dead()
        {
            if (hud && hud.fader) hud.fader.color = Color.black;
            if (player.GetComponent("FPController") is Behaviour fp) fp.enabled = false;
            var cc = player.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            if (affirmations) affirmations.Stop();
            ChaseState.StopMusic();
            foreach (var c in FindObjectsByType<AnaChaser>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
            if (_ana) _ana.gameObject.SetActive(false);
            var cam = Camera.main;
            if (hud) hud.SetPrompt("");
            foreach (var pi in FindObjectsByType<PlayerInteractor>(FindObjectsSortMode.None)) { pi.inputEnabled = false; pi.enabled = false; }
            foreach (var it in FindObjectsByType<Interactable>(FindObjectsSortMode.None)) it.enabled = false;
            var table = deadEye ? deadEye.parent : null;
            // you, under the sheet on this table: your feet stick out at the end, the tag on your toe
            Transform toe = null; Vector3 feetMid = Vector3.zero;
            var deadBody = deadPrefab ? deadPrefab : drainedPrefab;
            if (table && deadBody)
            {
                Vector3 feetEnd = table.TransformPoint(new Vector3(0, 0.9f, 1.02f));
                var body = Instantiate(deadBody);
                // arms down by your sides first (she was made standing with her arms out)
                ArmsDown(body);
                body.transform.SetPositionAndRotation(feetEnd, table.rotation * Quaternion.Euler(-90f, 0, 0));
                body.transform.localScale = Vector3.Scale(body.transform.localScale, new Vector3(1f, 1f, 0.62f));   // lying flat, a thin body under the sheet
                body.name = "You (dead)";
                var ch = body.GetComponent<AnaChaser>(); if (ch) Destroy(ch);
                foreach (var an in body.GetComponentsInChildren<Animation>(true)) an.enabled = false;
                foreach (var rd in body.GetComponentsInChildren<Renderer>(true)) { rd.gameObject.layer = 0; if (rd.name.StartsWith("Ana IV")) rd.enabled = false; }
                Transform toeL = null, toeR = null;
                foreach (var t in body.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.EndsWith("LeftToeBase") || (toeL == null && t.name.EndsWith("LeftFoot"))) toeL = t;
                    if (t.name.EndsWith("RightToeBase") || (toeR == null && t.name.EndsWith("RightFoot"))) toeR = t;
                }
                toe = toeL ? toeL : body.transform;
                feetMid = toeL && toeR ? (toeL.position + toeR.position) / 2f : toe.position;
                var tagSrc = table.Find("Toe Tag");
                if (tagSrc)
                {
                    tagSrc.SetParent(null, true);
                    tagSrc.position = feetMid + table.forward * 0.07f + Vector3.down * 0.17f;   // hangs from the big toe, below both feet
                    tagSrc.rotation = Quaternion.LookRotation(-table.forward, Vector3.up);
                    tagSrc.localScale = new Vector3(0.14f, 0.21f, 1f);
                    var tl = new GameObject("Tag Light").AddComponent<Light>();
                    tl.type = LightType.Point; tl.color = new Color(0.85f, 0.9f, 1f); tl.intensity = 1.4f; tl.range = 1.6f;
                    tl.transform.position = toe.position + Vector3.up * 0.45f + table.forward * 0.45f;
                    var string_ = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(string_.GetComponent<Collider>());
                    Vector3 top = tagSrc.position + Vector3.up * 0.1f, from = toe.position;
                    string_.transform.position = (top + from) / 2f; string_.transform.up = (from - top).normalized;
                    string_.transform.localScale = new Vector3(0.003f, Vector3.Distance(top, from) / 2f, 0.003f);
                }
            }
            if (deadSheet) deadSheet.SetActive(true);
            if (morgueHum) { _src.clip = morgueHum; _src.loop = true; _src.volume = 0.5f; _src.Play(); }
            void Put(Vector3 p, Vector3 look) { if (cam) { cam.transform.position = p; cam.transform.rotation = Quaternion.LookRotation(look - p, Vector3.up); } }
            // 1. under the sheet, looking up at the light
            if (cam && deadEye) { cam.transform.position = deadEye.position; cam.transform.rotation = deadEye.rotation; }
            yield return new WaitForSeconds(0.8f);
            if (hud) yield return hud.Fade(Color.black, new Color(0, 0, 0, 0), 2f);
            for (float t = 0; t < 2.5f; t += Time.deltaTime)
            {
                if (cam && deadEye) { cam.transform.position = deadEye.position; cam.transform.rotation = deadEye.rotation; }
                yield return null;
            }
            if (deadSheet) deadSheet.SetActive(false);
            if (table)
            {
                // 2. out of you, up and away: the table, the shape under the sheet
                Vector3 c = table.TransformPoint(new Vector3(0, 0.95f, 0.1f));
                Vector3 p0 = deadEye.position, p1 = table.TransformPoint(new Vector3(1.4f, 2.3f, -0.6f));
                for (float t = 0; t < 1f; t += Time.deltaTime / 3f)
                {
                    float e = Mathf.SmoothStep(0, 1, t);
                    Put(Vector3.Lerp(p0, p1, e), Vector3.Lerp(p0 + deadEye.forward, c, e));
                    yield return null;
                }
                yield return new WaitForSeconds(1.2f);
                // 3. down to the end of the table: your foot, the tag
                Vector3 f = feetMid != Vector3.zero ? feetMid : table.TransformPoint(new Vector3(0, 0.95f, 1.2f));
                Vector3 p2 = f + table.forward * 0.7f + Vector3.up * 0.05f;   // both feet, the tag under them
                for (float t = 0; t < 1f; t += Time.deltaTime / 2.5f)
                {
                    float e = Mathf.SmoothStep(0, 1, t);
                    Put(Vector3.Lerp(p1, p2, e), Vector3.Lerp(c, f + table.forward * 0.05f + Vector3.down * 0.08f, e));
                    yield return null;
                }
                yield return new WaitForSeconds(3f);
            }
            if (hud) yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 2f);
            yield return new WaitForSeconds(1f);
            // and you wake up in your bed. again.
            ChaseState.EndMorgue = false; ChaseState.Arrived = false; ChaseState.Active = false; ChaseState.Caught = 0;
            if (Application.CanStreamedLevelBeLoaded("Bedroom")) SceneManager.LoadScene("Bedroom");
        }

        /// Upper arms straight down along the body (for a model made in an A- or T-pose).
        private static void ArmsDown(GameObject body)
        {
            Transform hips = null, spine = null;
            var all = body.GetComponentsInChildren<Transform>(true);
            foreach (var t in all) { if (t.name.EndsWith(":Hips")) hips = t; if (t.name.EndsWith(":Spine2") || (spine == null && t.name.EndsWith(":Spine1"))) spine = t; }
            if (!hips || !spine) return;
            Vector3 down = (hips.position - spine.position).normalized;
            foreach (var side in new[] { "Left", "Right" })
            {
                Transform arm = null, fore = null;
                foreach (var t in all) { if (t.name.EndsWith(":" + side + "Arm")) arm = t; if (t.name.EndsWith(":" + side + "ForeArm")) fore = t; }
                if (!arm || !fore) continue;
                arm.rotation = Quaternion.FromToRotation(fore.position - arm.position, down) * arm.rotation;
            }
        }

        private void SetRunSpeed(float v)
        {
            var c = player ? player.GetComponent("FPController") : null;
            if (!c) return;
            var f = c.GetType().GetField("_movementSpeed", BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) f.SetValue(c, v);
        }
        private static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
