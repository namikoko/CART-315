using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace PinkBackrooms
{
    /// Runs the bathroom (level 03). You come out of the fridge into a small pink bathroom.
    /// The loop: turn on the shower so nobody hears, step on the scale, kneel at the toilet, scrub the rim,
    /// step on the scale again (it hasn't moved), brush your teeth at the mirror, leave through the door...
    /// and walk back into the same bathroom. The scale never shows a number. Only the line, and the needle that won't settle. Every time round it gets worse:
    /// loop 0 = food, loop 1 = blood and she collapses (chest), loop 2 = darker, the tap runs by itself, knocking,
    /// loop 3 = Ana is in the mirror, standing right behind her.
    public class BathroomDirector : MonoBehaviour
    {
        public enum Step { Busy, Water, WeighBefore, Toilet, Flush, Scrub, WeighAfter, Mirror, Door, Smash }

        public static BathroomDirector Instance { get; private set; }

        [Header("Refs")]
        public HUD hud;
        public Transform player;
        public PlayerInteractor interactor;
        public Volume volume;

        [Header("Arrival")]
        public Vector3 spawnPosition;
        public float spawnYaw;

        [Header("Loop")]
        [Tooltip("Which time round this is. 0 = food, 1 = blood (collapse), 2 = worse, 3+ = Ana.")]
        public int loop;
        public int anaLoop = 2;
        [Tooltip("Scrubs before she gives up on the stain. It never fully comes off.")]
        public int scrubsNeeded = 2;

        [Header("Things in the room")]
        public Interactable showerHandle;
        public Interactable toilet;
        public Interactable rim;
        public Interactable mirror;
        public Interactable scale;
        [Tooltip("The drum under the scale's window. It scrolls; the red line stays put.")]
        public Renderer scaleDial;
        public Transform scaleStand;
        public Transform scaleLook;
        public GameObject showerStream;
        public GameObject tapStream;
        [Tooltip("What came up: the tinted water and the lumps in the bowl.")]
        public Transform sick;
        [Tooltip("Splashes on the rim, the seat and the floor. Scrubbing takes them one by one; the last one never goes.")]
        public Renderer[] rimSplash = new Renderer[0];
        public Transform doorHinge;
        public Vector3 doorThreshold;
        public float thresholdRadius = 0.5f;
        [Tooltip("Where her eye goes when she kneels over the bowl, and where she looks.")]
        public Transform kneelEye;
        public Transform bowlCentre;
        [Tooltip("Where she stands to brush her teeth.")]
        public Transform mirrorEye;
        public Transform mirrorCentre;
        [Tooltip("One more appears each loop. Funeral flowers.")]
        public GameObject[] lilies = new GameObject[0];
        [Tooltip("Reflection-only. Switched on at the Ana loop.")]
        public GameObject ana;
        public ReflectionBody herReflection;

        [Header("Light")]
        public Light[] roomLights = new Light[0];
        public FlickerLight flicker;
        public Color[] lightByLoop = { new Color(1f, 0.72f, 0.82f), new Color(1f, 0.6f, 0.62f), new Color(0.72f, 0.82f, 0.68f), new Color(0.6f, 0.7f, 0.8f) };
        public float[] lightIntensityByLoop = { 1.4f, 1.2f, 0.85f, 0.6f };

        [Header("Sound")]
        public AudioSource shower;
        public AudioSource tap;
        public AudioSource heartbeat;
        public AudioSource drone;
        public AudioSource sfx;
        public AudioSource[] whispers = new AudioSource[0];
        public AudioClip tapOn, scrub, brushing, doorCreak, glassCrack, gasp, thud, lightsOut, earRing, zap, scaleClunk;
        public AudioClip[] heaves = new AudioClip[0];
        public AudioClip[] knocks = new AudioClip[0];
        public AudioClip flatline;
        public AudioClip flush;
        [Tooltip("The jump scare hit when Ana is behind you.")]
        public AudioClip scare;
        public AudioClip scareSting;
        public AudioClip spitSound;
        [Tooltip("Loops from RUN until the bedroom door shuts.")]
        public AudioClip chaseMusic;
        public AudioClip toothClink;

        [Header("The scale")]
        [Tooltip("What the scale says the first time. Change it here.")]
        public float startWeight = 50.6f;
        [Tooltip("How much each time you throw up takes off.")]
        public float dropPerPuke = 0.4f;
        public string unit = "kg";
        public int pukesPerRound = 3;
        [Tooltip("What the scale says after: it ticks down to this.")]
        public float weightAfter = 49.4f;
        [Tooltip("The scale's own little display (3D text).")]
        public TextMesh scaleReadout;

        [Header("The sink")]
        public GameObject spit;
        public GameObject tooth;
        [Tooltip("Blood on her lips in the mirror, after she spits.")]
        public GameObject lipsBlood;
        [Tooltip("The first time: just a chip off the front tooth.")]
        public GameObject chip;

        [Header("The end")]
        [Tooltip("Cracks over the glass, swapped in one stage per hit.")]
        public Renderer mirrorCracks;
        public Texture2D[] crackStages = new Texture2D[0];
        [Tooltip("Glass on the counter and the floor, shown when it goes.")]
        public GameObject shards;
        [Tooltip("If you don't break it, she does.")]
        public float chaseSeconds = 22f;
        public int hitsToBreak = 3;

        [Header("What comes up, by loop")]
        public Color[] stainByLoop = { new Color(0.78f, 0.66f, 0.42f), new Color(0.45f, 0.03f, 0.05f), new Color(0.2f, 0.01f, 0.02f), new Color(0.08f, 0f, 0f) };

        public Step Current { get; private set; } = Step.Busy;

        private readonly List<Behaviour> _frozen = new List<Behaviour>();
        private Vector3 _eyeOffset;
        private Camera _cam;
        private int _scrubs;
        private Vector3 _sickScale;
        private Vector3[] _splashScale = new Vector3[0];
        private float _dial, _dialRest;
        private float _pulse;          // chest: red at the edges, heart racing
        private float _spike;
        private float _whisperBoost;
        private float _doorAngle;
        private bool _silence;

        private ColorAdjustments _col; private Vignette _vig; private ChromaticAberration _ca; private LensDistortion _lens;
        private float _baseSat, _baseVig, _baseCa, _baseExp, _baseLens; private Color _baseFilter;

        private void Awake() { Instance = this; }

        [Tooltip("For testing: Play starts right at the jump scare in the mirror, then the chase. Untick for the whole bathroom.")]
        public bool startAtJumpScare = false;

        private IEnumerator Start()
        {
            _cam = interactor ? interactor.cam : player.GetComponentInChildren<Camera>();
            if (_cam) _eyeOffset = player.InverseTransformPoint(_cam.transform.position);
            if (_eyeOffset.y < 0.5f) _eyeOffset = new Vector3(0, 1.6f, 0);
            if (sick) _sickScale = sick.localScale;
            _splashScale = new Vector3[rimSplash.Length];
            for (int i = 0; i < rimSplash.Length; i++) if (rimSplash[i]) _splashScale[i] = rimSplash[i].transform.localScale;
            _dialRest = Random.Range(0.25f, 0.6f);
            SetDial(0f);
            if (ana) ana.SetActive(false);
            SetupLook();

            if (ChaseState.EndFloor) { yield return EndFloor(); yield break; }
            if (startAtJumpScare)
            {
                // testing: skip the bathroom, straight to her in the mirror
                FreezePlayer(true);
                StandAt(spawnPosition, spawnYaw);
                ResetRoom();
                ApplyLoop();
                if (hud && hud.fader) hud.fader.color = Color.black;
                yield return new WaitForSeconds(0.3f);
                if (hud) yield return hud.Fade(Color.black, new Color(0, 0, 0, 0), 0.5f);
                yield return AnaReveal();
                yield break;
            }
            FreezePlayer(true);
            StandAt(spawnPosition, spawnYaw);
            if (hud && hud.fader) hud.fader.color = Color.black;
            ResetRoom();
            ApplyLoop();
            yield return new WaitForSeconds(1.5f);
            yield return hud.Fade(Color.black, new Color(1f, 0.8f, 0.86f, 0.5f), 1.4f);
            StartCoroutine(hud.Fade(new Color(1f, 0.8f, 0.86f, 0.5f), new Color(1f, 0.8f, 0.86f, 0f), 2f));
            FreezePlayer(false);
            Begin();
        }

        /// After the flatline: on the bathroom floor, the shower running. Shallow breaths. Then the bedroom, from the start.
        private IEnumerator EndFloor()
        {
            FreezePlayer(true);
            if (hud && hud.fader) hud.fader.color = Color.black;
            ResetRoom();
            StartWater(false);
            Vector3 floor = new Vector3(spawnPosition.x, 0.16f, spawnPosition.z);
            Vector3 look = showerStream ? showerStream.transform.position : floor + Vector3.forward;
            Vector3 to = look - floor;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            PlaceEye(floor, yaw, -18f);
            SetRoll(70f);
            yield return new WaitForSeconds(1.2f);
            StartCoroutine(hud.Fade(Color.black, new Color(0, 0, 0, 0), 3f));
            for (float t = 0; t < 8f; t += Time.deltaTime)
            {
                PlaceEye(floor + Vector3.up * Mathf.Sin(t * 5f) * 0.006f, yaw, -18f);
                yield return null;
            }
            yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 2f);
            yield return new WaitForSeconds(1f);
            ChaseState.EndFloor = false; ChaseState.Arrived = false; ChaseState.Active = false; ChaseState.Caught = 0;
            if (Application.CanStreamedLevelBeLoaded("Bedroom")) UnityEngine.SceneManagement.SceneManager.LoadScene("Bedroom");
        }

        // ---------------------------------------------------------------- the loop

        private void Begin()
        {
            _weight = startWeight;   // the binge put it all back. every round starts here again.
            if (loop >= 2)
            {
                // it's already running. she didn't touch it.
                StartWater(false);
                SetStep(Step.WeighBefore);
                if (hud) hud.ShowLine("the shower's already on. you didn't touch it.");
            }
            else
            {
                SetStep(Step.Water);
                if (hud) hud.ShowLine("turn the shower on. so nobody hears.");
            }
        }

        private void SetStep(Step s)
        {
            Current = s;
            if (showerHandle) showerHandle.enabled = s == Step.Water;
            if (scale) scale.enabled = s == Step.WeighBefore || s == Step.WeighAfter;
            if (toilet) { toilet.enabled = s == Step.Toilet || s == Step.Flush; toilet.verb = s == Step.Flush ? "flush" : "kneel"; }
            if (rim) rim.enabled = s == Step.Scrub;   // clean the line of sick inside the bowl
            if (mirror) mirror.enabled = s == Step.Mirror || s == Step.Smash;
        }

        private void ResetRoom()
        {
            if (shower) shower.Stop();
            if (tap) tap.Stop();
            if (showerStream) showerStream.SetActive(false);
            if (tapStream) tapStream.SetActive(false);
            if (sick) sick.gameObject.SetActive(false);
            foreach (var r in rimSplash) if (r) r.gameObject.SetActive(false);
            SetDial(0f);
            _scrubs = 0;
            if (spit) spit.SetActive(false);
            if (tooth) tooth.SetActive(false);
            if (lipsBlood) lipsBlood.SetActive(false);
            if (chip) chip.SetActive(false);
            if (scaleReadout) scaleReadout.text = "";
            SetDoor(0f);
            for (int i = 0; i < lilies.Length; i++) if (lilies[i]) lilies[i].SetActive(i < loop);
        }

        private void ApplyLoop()
        {
            int k = Mathf.Clamp(loop, 0, lightByLoop.Length - 1);
            foreach (var l in roomLights)
                if (l) { l.color = lightByLoop[k]; }
            if (flicker)
            {
                flicker.eventRate = 0.2f + loop * 0.5f;
                flicker.SetMode(FlickerLight.Mode.Flicker);
            }
            for (int i = 0; i < roomLights.Length; i++)
                if (roomLights[i]) roomLights[i].intensity = lightIntensityByLoop[Mathf.Clamp(loop, 0, lightIntensityByLoop.Length - 1)];
            if (flicker) flicker.SendMessage("Init", SendMessageOptions.DontRequireReceiver);   // re-read the new base brightness
            if (drone) drone.volume = 0.1f + loop * 0.05f;
        }

        // ---------------------------------------------------------------- interactions (hooked from the Interactables)

        public void UseShower()
        {
            if (Current != Step.Water) return;
            StartWater(true);
            SetStep(Step.WeighBefore);
            if (hud) hud.ShowLine("weigh yourself.");
        }

        public void UseScale()
        {
            if (Current != Step.WeighBefore && Current != Step.WeighAfter) return;
            StartCoroutine(Weigh(Current == Step.WeighAfter));
        }

        private void StartWater(bool byHand)
        {
            if (byHand && sfx && tapOn) sfx.PlayOneShot(tapOn, 0.7f);
            if (shower) { shower.volume = 0.25f + loop * 0.12f; shower.Play(); }
            if (showerStream) showerStream.SetActive(true);
        }

        public void UseToilet()
        {
            if (Current == Step.Flush) { StartCoroutine(Flush()); return; }
            if (Current != Step.Toilet) return;
            StartCoroutine(Sick());
        }

        /// Flush it. It swirls and goes. The line it left on the inside of the bowl doesn't.
        private IEnumerator Flush()
        {
            SetStep(Step.Busy);
            if (sfx && flush) sfx.PlayOneShot(flush, 0.9f);
            yield return new WaitForSeconds(0.25f);
            if (sick && sick.gameObject.activeSelf)
            {
                Vector3 s0 = sick.localScale; Quaternion r0 = sick.localRotation;
                for (float t = 0; t < 1f; t += Time.deltaTime / 2.2f)
                {
                    float e = t * t;
                    sick.localRotation = r0 * Quaternion.Euler(0, 540f * e, 0);
                    sick.localScale = new Vector3(s0.x * (1 - e), s0.y, s0.z * (1 - e));
                    yield return null;
                }
                sick.gameObject.SetActive(false);
                sick.localScale = s0; sick.localRotation = r0;
            }
            yield return new WaitForSeconds(0.6f);
            if (hud) hud.ShowLine("clean it. nobody can know.");
            SetStep(Step.Scrub);
        }

        public void Scrub()
        {
            if (Current != Step.Scrub) return;
            _scrubs++;
            if (sfx && scrub) sfx.PlayOneShot(scrub, 0.8f);
            // the line comes off piece by piece
            int gone = Mathf.CeilToInt(rimSplash.Length * Mathf.Clamp01(_scrubs / (float)scrubsNeeded));
            for (int i = 0; i < rimSplash.Length && i < gone; i++) if (rimSplash[i]) rimSplash[i].gameObject.SetActive(false);
            if (_scrubs >= scrubsNeeded)
            {
                if (hud) hud.ShowLine("weigh yourself again.");
                SetStep(Step.WeighAfter);
            }
        }

        public void UseMirror()
        {
            if (Current == Step.Smash) { StartCoroutine(Hit()); return; }
            if (Current != Step.Mirror) return;
            StartCoroutine(Brush());
        }

        // ---------------------------------------------------------------- sequences

        private float _weight = -1f;
        public float Weight { get { if (_weight < 0) _weight = startWeight; return _weight; } }
        private int _pukedThisRound;

        /// When the sick actually comes up in each sound (seconds): the puddle grows only during these.
        private static Vector2[] GushTimes(int i)
        {
            switch (i)
            {
                case 0: return new[] { new Vector2(1.15f, 2.4f) };                          // gag... then it comes
                case 1: return new[] { new Vector2(1.0f, 2.2f) };                           // one big one
                default: return new[] { new Vector2(0.95f, 2.1f), new Vector2(4.2f, 5.9f) }; // the blood: twice
            }
        }

        private Transform[] _stagePivots;

        /// A pivot in the middle of each stage's puddle, so it can spread out from the centre.
        private Transform StagePivot(int stage)
        {
            if (!sick) return null;
            if (_stagePivots == null)
            {
                _stagePivots = new Transform[4];
                var all = sick.GetComponentsInChildren<Renderer>(true);
                // pools first (they set the centre), then the chunks join the first puddle
                var ordered = new System.Collections.Generic.List<Renderer>();
                foreach (var r in all) if (r.name.Contains("Sick Pool ")) ordered.Add(r);
                foreach (var r in all) if (r.name.StartsWith("Sick Chunks")) ordered.Add(r);
                foreach (var r in ordered)
                {
                    int st = 0;
                    int at = r.name.IndexOf("Sick Pool ", System.StringComparison.Ordinal);
                    if (at >= 0) int.TryParse(r.name.Substring(at + 10, 1), out st);
                    else st = 1;
                    if (st < 1 || st > 3) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (_stagePivots[st] == null)
                    {
                        Vector3 c = mf && mf.sharedMesh ? r.transform.TransformPoint(mf.sharedMesh.bounds.center) : r.transform.position;
                        var pv = new GameObject("Stage " + st + " Pivot").transform;
                        pv.SetParent(sick, true);
                        pv.position = c;
                        _stagePivots[st] = pv;
                    }
                    r.transform.SetParent(_stagePivots[st], true);
                }
            }
            return stage >= 1 && stage <= 3 ? _stagePivots[stage] : null;
        }

        private static bool EPressed()
        {
            var kb = Keyboard.current; var m = Mouse.current;
            return (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (m != null && m.leftButton.wasPressedThisFrame);
        }

        /// Kneel at the bowl. Throw up three times, one [E] each. The first round it's food, food... then blood.
        /// After that it's blood every time, darker each round.
        private IEnumerator Sick()
        {
            SetStep(Step.Busy);
            FreezePlayer(true);
            Vector3 from = EyeNow();
            Vector2 look0 = GetLook();
            Vector3 to = kneelEye ? kneelEye.position : from + Vector3.down;
            Vector3 dir = bowlCentre ? (bowlCentre.position - to) : Vector3.forward;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(-dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.1f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                PlaceEye(Vector3.Lerp(from, to, e), Mathf.LerpAngle(look0.x, yaw, e), Mathf.Lerp(look0.y, pitch, e));
                yield return null;
            }
            PlaceEye(to, yaw, pitch);
            _pukedThisRound = 0;

            string[] after = { "not enough.", "again.", "...that's blood." };
            for (int i = 0; i < pukesPerRound; i++)
            {
                if (hud) hud.SetPrompt(i == 0 ? "Press [E] to throw up" : "Press [E] to throw up again");
                yield return null;
                while (!EPressed()) yield return null;
                if (hud) hud.SetPrompt("");

                // the sound and what comes out are one thing: the puddle spreads while you hear it come up
                var stagePivot = StagePivot(i + 1);
                if (sick)
                {
                    sick.gameObject.SetActive(true);
                    foreach (var pr in sick.GetComponentsInChildren<Renderer>(true))
                    {
                        int at = pr.name.IndexOf("Sick Pool ", System.StringComparison.Ordinal);
                        if (at >= 0 && int.TryParse(pr.name.Substring(at + 10, 1), out int stage)) pr.gameObject.SetActive(stage <= i + 1);
                    }
                    if (stagePivot) stagePivot.localScale = new Vector3(0.001f, 1f, 0.001f);
                }
                var clip = heaves.Length > 0 ? heaves[Mathf.Min(i, heaves.Length - 1)] : null;
                if (sfx && clip) sfx.PlayOneShot(clip, 1f);
                _spike = Mathf.Max(_spike, 0.6f + i * 0.15f);
                Vector2[] gush = GushTimes(i);
                float end = gush[gush.Length - 1].y;
                Vector3 toBowl = bowlCentre ? (bowlCentre.position - to).normalized : Vector3.forward;
                for (float t = 0; t < end; t += Time.deltaTime)
                {
                    // how far along the gushes are (0 -> 1 across all of them), and whether one is happening right now
                    float grown = 0f, total = 0f, now = 0f;
                    foreach (var w in gush) total += w.y - w.x;
                    foreach (var w in gush)
                    {
                        grown += Mathf.Clamp(t - w.x, 0f, w.y - w.x);
                        if (t > w.x - 0.15f && t < w.y) now = Mathf.Max(now, Mathf.Sin(Mathf.Clamp01((t - w.x + 0.15f) / (w.y - w.x + 0.15f)) * Mathf.PI));
                    }
                    float k = total > 0 ? Mathf.SmoothStep(0, 1, grown / total) : 1f;
                    if (stagePivot) stagePivot.localScale = new Vector3(Mathf.Max(0.001f, k), 1f, Mathf.Max(0.001f, k));
                    // the body heaves with it: head down into the bowl, shaking
                    Vector3 shake = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0) * 0.004f * now;
                    PlaceEye(to + Vector3.down * 0.13f * now + toBowl * 0.09f * now + shake, yaw + Random.Range(-1f, 1f) * now, pitch - 14f * now);
                    if (now > 0.5f) _spike = Mathf.Max(_spike, 0.8f);
                    yield return null;
                }
                if (stagePivot) stagePivot.localScale = Vector3.one;
                PlaceEye(to, yaw, pitch);
                Color c = stainByLoop[0];
                int shown = Mathf.CeilToInt(rimSplash.Length * (i + 1f) / pukesPerRound);
                for (int r = 0; r < rimSplash.Length && r < shown; r++)
                    if (rimSplash[r] && !rimSplash[r].gameObject.activeSelf)
                    {
                        rimSplash[r].gameObject.SetActive(true);
                        rimSplash[r].transform.localScale = _splashScale[r];
                        if (!rimSplash[r].name.Contains("--")) SetColour(rimSplash[r], Vary(c, rimSplash[r].GetInstanceID()));
                    }
                _pukedThisRound++;
                if (i == pukesPerRound - 1) break;        // the last one: straight down, no pause
                yield return new WaitForSeconds(0.6f);
                if (hud && i < after.Length) hud.ShowLine(after[i]);
                yield return new WaitForSeconds(0.6f);
            }

            if (hud) hud.ShowLine("...that's blood. my chest...");
            yield return Collapse(to, yaw);     // the heart. as soon as it's out.

            Vector3 stand = to - (bowlCentre ? new Vector3(bowlCentre.position.x - to.x, 0, bowlCentre.position.z - to.z).normalized * 0.25f : Vector3.zero);
            stand.y = 0.05f;
            StandAt(stand, yaw, -20f);
            FreezePlayer(false);
            if (hud) hud.ShowLine("flush it.");
            SetStep(Step.Flush);
        }

        /// Step on the scale and look down at the little window. Silence, then the heart. The drum spins and blurs.
        /// Before: it settles on a line. After: it settles on exactly the same line. Nothing changed.
        /// From the third time round it doesn't settle at all. There is never a number.
        private void ShowWeight(float w, float alpha = 1f)
        {
            string s = w.ToString("0.0") + " " + unit;
            if (scaleReadout) scaleReadout.text = alpha < 0.5f && Random.value < 0.5f ? "" : w.ToString("0.0");
        }

        private void HideWeight()
        {
            if (scaleReadout) scaleReadout.text = "";
        }

        /// Step on the scale and look down. Silence, then the heart. The number.
        /// After: it ticks down, once for every time you threw up. It's never enough.
        private IEnumerator Weigh(bool after)
        {
            SetStep(Step.Busy);
            FreezePlayer(true);
            Vector3 from = player.position;
            Vector2 look0 = GetLook();
            Vector3 to = scaleStand ? scaleStand.position : from; to.y = from.y;
            Vector3 dir = scaleLook ? scaleLook.position - (to + Vector3.up * _eyeOffset.y) : Vector3.down;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.8f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                StandAt(Vector3.Lerp(from, to, e), Mathf.LerpAngle(look0.x, yaw, e), Mathf.Lerp(look0.y, pitch, e));
                yield return null;
            }
            StandAt(to, yaw, pitch);
            if (sfx && scaleClunk) sfx.PlayOneShot(scaleClunk, 0.9f);
            // bend over it to read it
            Vector3 eyeStand = EyeNow(), eyeBent = eyeStand;
            if (scaleLook)
            {
                Vector3 flat = new Vector3(eyeStand.x - scaleLook.position.x, 0, eyeStand.z - scaleLook.position.z);
                eyeBent = scaleLook.position + Vector3.up * 0.72f + flat.normalized * 0.22f;
                Vector3 dd = scaleLook.position - eyeBent;
                float by = Mathf.Atan2(dd.x, dd.z) * Mathf.Rad2Deg, bp = Mathf.Atan2(dd.y, new Vector2(dd.x, dd.z).magnitude) * Mathf.Rad2Deg;
                for (float t = 0; t < 1f; t += Time.deltaTime / 0.6f)
                {
                    float e = Mathf.SmoothStep(0, 1, t);
                    PlaceEye(Vector3.Lerp(eyeStand, eyeBent, e), Mathf.LerpAngle(yaw, by, e), Mathf.Lerp(pitch, bp, e));
                    yield return null;
                }
            }

            yield return new WaitForSeconds(0.4f);

            // the digits spin before they land. from the third round they glitch first.
            float shown = after ? Weight : Weight;
            float spin = loop >= 2 ? 1.6f : 0.9f;
            for (float t = 0; t < spin; t += Time.deltaTime)
            {
                ShowWeight(shown + Random.Range(-3f, 3f) * (1 - t / spin), Mathf.Clamp01(t * 3f));
                yield return null;
            }
            ShowWeight(Weight);
            yield return new WaitForSeconds(0.8f);

            if (after)
            {
                // once for every time you threw up
                while (Weight > weightAfter + 0.01f)
                {
                    _weight = Mathf.Max(weightAfter, Weight - dropPerPuke);
                    ShowWeight(Weight);
                    if (sfx && scaleClunk) sfx.PlayOneShot(scaleClunk, 0.35f);
                    yield return new WaitForSeconds(0.55f);
                }
                yield return new WaitForSeconds(0.6f);
                if (hud) hud.ShowLine(loop == 0 ? "still not enough." : "it's not enough.");
            }
            yield return new WaitForSeconds(1.2f);
            HideWeight();
            if (scaleLook) StandAt(to, yaw, pitch);

            Vector2 l = GetLook();
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.5f) { SetLook(l.x, Mathf.Lerp(l.y, -25f, Mathf.SmoothStep(0, 1, t))); yield return null; }
            FreezePlayer(false);
            if (!after && hud) hud.ShowLine("get it out.");
            if (after && hud) hud.ShowLine("brush your teeth.");
            SetStep(after ? Step.Mirror : Step.Toilet);
        }

        private void SetDial(float v)
        {
            _dial = v;
            if (!scaleDial) return;
            var m = scaleDial.material;
            m.SetTextureOffset("_BaseMap", new Vector2(v, 0));
            if (m.HasProperty("_EmissionMap")) m.SetTextureOffset("_EmissionMap", new Vector2(v, 0));
        }

        private static Color Vary(Color c, int seed)
        {
            var r = new System.Random(seed);
            float v = 0.85f + (float)r.NextDouble() * 0.3f;
            return new Color(Mathf.Clamp01(c.r * v), Mathf.Clamp01(c.g * v * (0.9f + (float)r.NextDouble() * 0.2f)), Mathf.Clamp01(c.b * v), 1f);
        }

        /// The chest. It feels like a heart attack. She goes down on the tiles and can't get up for a while.
        private IEnumerator Collapse(Vector3 from, float yaw)
        {
            if (sfx && thud) sfx.PlayOneShot(thud, 1f);
            _pulse = 1f;
            Vector3 flat = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 floor = new Vector3(from.x, 0.16f, from.z) - flat * 0.45f;
            float roll1 = 78f;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.7f)
            {
                float e = t * t;
                PlaceEye(Vector3.Lerp(from, floor, e), yaw + 40f * e, Mathf.Lerp(-30f, -4f, e));
                SetRoll(Mathf.Lerp(0f, roll1, e));
                yield return null;
            }
            if (sfx && thud) sfx.PlayOneShot(thud, 0.6f);
            if (sfx && earRing) sfx.PlayOneShot(earRing, 0.5f);
            // lying there. the shower is still running. the heart is too fast.
            StartCoroutine(hud.Fade(new Color(0.25f, 0, 0, 0f), new Color(0.25f, 0, 0, 0.55f), 2.5f));
            for (float t = 0; t < 4.5f; t += Time.deltaTime)
            {
                // short, shallow breaths
                PlaceEye(floor + Vector3.up * Mathf.Sin(t * 5.5f) * 0.006f, yaw + 40f, -4f);
                yield return null;
            }
            yield return hud.Fade(new Color(0.25f, 0, 0, 0.55f), new Color(0, 0, 0, 0.9f), 1.5f);
            yield return new WaitForSeconds(1.2f);
            if (sfx && gasp) sfx.PlayOneShot(gasp, 0.9f);
            _pulse = 0.6f;
            StartCoroutine(hud.Fade(new Color(0, 0, 0, 0.9f), new Color(0, 0, 0, 0f), 2.0f));

            // 1. roll over and push up onto hands and knees, looking down at the tiles
            Vector3 fours = new Vector3(floor.x, 0.55f, floor.z) + flat * 0.1f;
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.6f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                SetRoll(Mathf.Lerp(roll1, 0f, Mathf.Clamp01(e * 1.3f)));
                PlaceEye(Vector3.Lerp(floor, fours, e) + Vector3.down * Mathf.Sin(e * Mathf.PI) * 0.05f, yaw + 40f * (1 - e), Mathf.Lerp(-4f, -72f, e));
                yield return null;
            }
            SetRoll(0f);
            // 2. stay there. breathe. the arms shake.
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                PlaceEye(fours + Vector3.up * Mathf.Sin(t * 4f) * 0.012f + Vector3.right * Mathf.Sin(t * 37f) * 0.002f, yaw, -72f + Mathf.Sin(t * 4f) * 2f);
                yield return null;
            }
            // 3. reach for the toilet and pull up onto the knees
            Vector3 kneel = new Vector3(from.x, 0.92f, from.z) - flat * 0.3f;
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.3f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                PlaceEye(Vector3.Lerp(fours, kneel, e), yaw, Mathf.Lerp(-72f, -35f, e));
                yield return null;
            }
            for (float t = 0; t < 0.7f; t += Time.deltaTime) { PlaceEye(kneel + Vector3.up * Mathf.Sin(t * 4f) * 0.008f, yaw, -35f); yield return null; }
            // 4. stand. too fast. the head rush.
            Vector3 stand = new Vector3(from.x, 0.05f + _eyeOffset.y, from.z) - flat * 0.25f;
            StartCoroutine(hud.Fade(new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0.75f), 0.9f));
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.5f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                SetRoll(Mathf.Sin(e * Mathf.PI) * 7f);
                PlaceEye(Vector3.Lerp(kneel, stand, e), yaw + Mathf.Sin(e * Mathf.PI) * 6f, Mathf.Lerp(-35f, -15f, e));
                yield return null;
            }
            // sway while the dark clears
            StartCoroutine(hud.Fade(new Color(0, 0, 0, 0.75f), new Color(0, 0, 0, 0f), 1.6f));
            for (float t = 0; t < 1.8f; t += Time.deltaTime)
            {
                float k = 1f - t / 1.8f;
                SetRoll(Mathf.Sin(t * 3.2f) * 5f * k);
                PlaceEye(stand + new Vector3(Mathf.Sin(t * 2.1f), 0, Mathf.Cos(t * 1.7f)) * 0.03f * k + Vector3.down * 0.04f * k, yaw + Mathf.Sin(t * 2.5f) * 4f * k, -15f);
                yield return null;
            }
            SetRoll(0);
            _pulse = 0.35f;
        }

        /// Brush, looking down into the sink. Spit: blood, and a tooth in it. Then look up.
        private IEnumerator Brush()
        {
            SetStep(Step.Busy);
            FreezePlayer(true);
            Vector3 basin = spit ? spit.transform.position : mirrorCentre.position + Vector3.down * 0.65f;
            // stand at the sink, head down over the basin. the mirror stays out of sight.
            Vector3 from = EyeNow(); Vector2 look0 = GetLook();
            Vector3 eye = mirrorEye.position + Vector3.down * 0.12f + new Vector3(basin.x - mirrorEye.position.x, 0, basin.z - mirrorEye.position.z).normalized * 0.12f;
            Vector3 d = basin - eye;
            float sy = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, sp = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.7f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                PlaceEye(Vector3.Lerp(from, eye, e), Mathf.LerpAngle(look0.x, sy, e), Mathf.Lerp(look0.y, sp, e));
                yield return null;
            }
            AudioSource b = null;
            if (brushing) { b = gameObject.AddComponent<AudioSource>(); b.clip = brushing; b.loop = true; b.volume = 0.55f; b.Play(); }
            for (float t = 0; t < 2.2f; t += Time.deltaTime)
            {
                // the head moves with the brush
                PlaceEye(eye + Vector3.up * Mathf.Sin(t * 22f) * 0.004f, sy + Mathf.Sin(t * 11f) * 0.8f, sp);
                yield return null;
            }
            if (b) Destroy(b);

            // lean in and spit
            Vector3 lean = eye + Vector3.down * 0.1f + new Vector3(d.x, 0, d.z).normalized * 0.06f;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.35f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                PlaceEye(Vector3.Lerp(eye, lean, e), sy, Mathf.Lerp(sp, sp - 6f, e));
                yield return null;
            }
            // the spit lands 0.35s into its sound: the head jerks forward, and the blood hits the sink on that exact frame
            const float spitAt = 0.35f;
            if (sfx && spitSound) sfx.PlayOneShot(spitSound, 1f);
            else if (sfx && heaves.Length > 0) sfx.PlayOneShot(heaves[0], 0.5f);
            Vector3 spitScale = spit ? spit.transform.localScale : Vector3.one;
            for (float t = 0; t < spitAt; t += Time.deltaTime)
            {
                float j = Mathf.Sin(Mathf.Clamp01(t / spitAt) * Mathf.PI * 0.5f);
                PlaceEye(lean + new Vector3(d.x, 0, d.z).normalized * 0.03f * j + Vector3.down * 0.02f * j, sy, sp - 6f - 4f * j);
                yield return null;
            }
            if (spit)
            {
                spit.SetActive(true);
                foreach (var r in spit.GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith("Foam") || r.name.StartsWith("Drip")) SetColour(r, new Color(0.55f, 0.04f, 0.07f));
            }
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.25f)
            {
                float e = 1f - (1f - t) * (1f - t);
                if (spit) spit.transform.localScale = new Vector3(spitScale.x * Mathf.Lerp(0.35f, 1f, e), spitScale.y, spitScale.z * Mathf.Lerp(0.35f, 1f, e));
                PlaceEye(Vector3.Lerp(lean + new Vector3(d.x, 0, d.z).normalized * 0.03f + Vector3.down * 0.02f, lean, e), sy, sp - 6f - 4f * (1 - e));
                yield return null;
            }
            if (spit) spit.transform.localScale = spitScale;
            yield return new WaitForSeconds(0.4f);
            if (lipsBlood) lipsBlood.SetActive(true);
            if (tooth)
            {
                tooth.SetActive(true);
                if (sfx && toothClink) sfx.PlayOneShot(toothClink, 0.9f);
                _spike = 1f;
                // lean right in. it's a tooth. it's yours.
                Vector3 tp = tooth.transform.position;
                Vector3 close = tp + Vector3.up * 0.2f + new Vector3(lean.x - tp.x, 0, lean.z - tp.z).normalized * 0.07f;
                Vector3 td = tp - close;
                float ty = Mathf.Atan2(td.x, td.z) * Mathf.Rad2Deg, tpch = Mathf.Atan2(td.y, new Vector2(td.x, td.z).magnitude) * Mathf.Rad2Deg;
                for (float t = 0; t < 1f; t += Time.deltaTime / 0.6f)
                {
                    float e = Mathf.SmoothStep(0, 1, t);
                    PlaceEye(Vector3.Lerp(lean, close, e), Mathf.LerpAngle(sy, ty, e), Mathf.Lerp(sp - 6f, tpch, e));
                    yield return null;
                }
                if (hud) hud.ShowLine("...a tooth.");
                for (float t = 0; t < 1.6f; t += Time.deltaTime) { PlaceEye(close + Vector3.up * Mathf.Sin(t * 6f) * 0.002f, ty, tpch); yield return null; }
                for (float t = 0; t < 1f; t += Time.deltaTime / 0.5f)
                {
                    float e = Mathf.SmoothStep(0, 1, t);
                    PlaceEye(Vector3.Lerp(close, lean, e), Mathf.LerpAngle(ty, sy, e), Mathf.Lerp(tpch, sp - 6f, e));
                    yield return null;
                }
            }
            yield return new WaitForSeconds(0.8f);
            // look up
            yield return AnaReveal();
        }

        /// Round two: for a fraction of a second, someone is standing behind you in the mirror.
        private IEnumerator AnaFlash()
        {
            if (!ana) yield break;
            ana.SetActive(true);
            if (sfx && zap) sfx.PlayOneShot(zap, 0.5f);
            _spike = 1f;
            yield return new WaitForSeconds(0.18f);
            ana.SetActive(false);
        }

        private IEnumerator Glitch(float seconds)
        {
            if (flicker) flicker.SetMode(FlickerLight.Mode.Off);
            if (sfx && zap && Random.value < 0.5f) sfx.PlayOneShot(zap, 0.25f);
            yield return new WaitForSeconds(seconds);
            if (flicker) flicker.SetMode(FlickerLight.Mode.Flicker);
        }

        private IEnumerator OpenDoor()
        {
            if (sfx && doorCreak) sfx.PlayOneShot(doorCreak, 0.8f);
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.6f)
            {
                SetDoor(Mathf.SmoothStep(0, 95f, t));
                yield return null;
            }
            SetDoor(95f);
        }

        private void SetDoor(float angle)
        {
            _doorAngle = angle;
            if (doorHinge) doorHinge.localRotation = Quaternion.Euler(0, -angle, 0);
        }

        private IEnumerator Loop()
        {
            SetStep(Step.Busy);
            FreezePlayer(true);
            yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 0.5f);
            loop++;
            ResetRoom();
            ApplyLoop();
            StandAt(spawnPosition, spawnYaw);
            yield return new WaitForSeconds(0.9f);
            if (loop >= 2 && sfx && knocks.Length > 0)
            {
                for (int i = 0; i < 3; i++) { sfx.PlayOneShot(knocks[Random.Range(0, knocks.Length)], 0.9f); yield return new WaitForSeconds(0.45f); }
            }
            yield return hud.Fade(Color.black, new Color(0, 0, 0, 0), 0.8f);
            FreezePlayer(false);
            Begin();
        }

        /// The last time round. You look up from the sink and she's standing right behind you.
        /// The door is shut. She keeps coming closer, only in the glass. Break the mirror and she's gone...
        /// and the thing in the broken mirror is you. You look like her now. The heart stops. It starts again from the beginning.
        /// Debug: run the jump scare on its own.
        public void DebugScare() { StartCoroutine(AnaReveal()); }

        private IEnumerator AnaReveal()
        {
            SetStep(Step.Busy);
            FreezePlayer(true);
            if (_fig == null && ana) _fig = ana.GetComponent<AnaFigure>();
            if (_fig) { _fig.behind = 0.32f; _fig.side = 0.22f; _fig.creepPerSecond = 0f; }
            // look up. fast.
            yield return MoveEyeTo(mirrorEye, mirrorCentre, 0.3f);
            // 1. she's behind you in the glass. half a second.
            if (ana) ana.SetActive(true);
            if (sfx && zap) sfx.PlayOneShot(zap, 0.8f);
            _spike = 1f;
            yield return new WaitForSeconds(0.5f);
            // 2. the lights die. the scream starts in the dark.
            if (flicker) flicker.SetMode(FlickerLight.Mode.Off);
            if (hud && hud.fader) hud.fader.color = Color.black;
            if (sfx && scare) sfx.PlayOneShot(scare, 1f);
            yield return new WaitForSeconds(0.35f);
            // 3. lights back: she's not in the mirror. she's right in front of your face.
            Vector3 eyeNow = EyeNow(); Vector2 lk = GetLook();
            Vector3 fwd = _cam ? _cam.transform.forward : Vector3.forward; fwd.y = 0; fwd.Normalize();
            var layers = new System.Collections.Generic.List<(GameObject, int)>();
            if (ana)
            {
                if (_fig) _fig.enabled = false;
                foreach (var tr in ana.GetComponentsInChildren<Transform>(true)) { layers.Add((tr.gameObject, tr.gameObject.layer)); tr.gameObject.layer = 0; }
                // turn her to face you, then slide her so her face is a hand's width from yours
                ana.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
                Transform face = null, headB = null;
                foreach (var tr in ana.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name == "headfront") face = tr;
                    if (tr.name.EndsWith("Head") && headB == null) headB = tr;
                }
                Transform aim = face ? face : headB ? headB : (_fig ? _fig.head : null);
                Vector3 target = eyeNow + fwd * 0.2f - Vector3.up * 0.02f;   // close enough that her face fills the screen
                if (aim) ana.transform.position += target - aim.position;
                else ana.transform.position = eyeNow + fwd * 0.3f - Vector3.up * 1.55f;
            }
            if (flicker) flicker.SetMode(FlickerLight.Mode.On);
            if (hud && hud.fader) hud.fader.color = new Color(0.7f, 0f, 0f, 0.35f);
            if (sfx && scareSting) sfx.PlayOneShot(scareSting, 1f);
            if (sfx && thud) sfx.PlayOneShot(thud, 1f);
            _pulse = 1f; _whisperBoost = 1f;
            for (float t = 0; t < 0.75f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.75f;
                _spike = 1f;
                PlaceEye(eyeNow + new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * 0.025f * k,
                         lk.x + Random.Range(-4f, 4f) * k, 0f + Random.Range(-4f, 4f) * k);
                if (hud && hud.fader) hud.fader.color = new Color(0.7f, 0f, 0f, Random.value < 0.3f ? 0.5f : 0.15f);
                yield return null;
            }
            // 4. black again. she's gone.
            if (hud && hud.fader) hud.fader.color = Color.black;
            if (ana)
            {
                foreach (var (go, l) in layers) if (go) go.layer = l;
                if (_fig) _fig.enabled = true;
                ana.SetActive(false);
            }
            yield return new WaitForSeconds(0.25f);
            if (hud && hud.fader) hud.fader.color = new Color(0, 0, 0, 0);
            if (flicker) { flicker.SetMode(FlickerLight.Mode.Flicker); flicker.eventRate = 6f; }
            // the door behind you bursts open. run.
            if (sfx && thud) sfx.PlayOneShot(thud, 1f);
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.25f) { SetDoor(Mathf.Lerp(0, 100f, t)); yield return null; }
            SetDoor(100f);
            ChaseState.Caught = 0;
            // keeps playing through the kitchen and the hallway, until the bedroom door shuts
            _chaseSrc = ChaseState.Music(chaseMusic);
            if (hud) hud.ShowLine("RUN.");
            ChaseState.Active = true;
            // back on your feet where you're standing (the scare moved only the eyes): walking works again
            {
                Vector3 here = _cam ? _cam.transform.position : player.position;
                // already turned around, facing the open door: just run
                Vector3 toDoor = doorThreshold - here; toDoor.y = 0;
                float yawDoor = toDoor.sqrMagnitude > 1e-4f ? Mathf.Atan2(toDoor.x, toDoor.z) * Mathf.Rad2Deg : GetLook().x;
                StandAt(new Vector3(here.x, spawnPosition.y, here.z), yawDoor);
            }
            FreezePlayer(false);
            var ccOn = player.GetComponent<CharacterController>(); if (ccOn) ccOn.enabled = true;
            ChaseState.GrabCursor();
            SetStep(Step.Door);
        }

        private AudioSource _chaseSrc;

        /// Out of the bathroom, back through the fridge, into the kitchen. She's coming.
        private IEnumerator RunToKitchen()
        {
            SetStep(Step.Busy);
            yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 0.25f);
            if (Application.CanStreamedLevelBeLoaded("Kitchen")) SceneManager.LoadScene("Kitchen");
        }

        private AnaFigure _fig;
        private int _hits;
        private bool _dead, _hitting;

        private IEnumerator Hit()
        {
            if (_hitting || _dead) yield break;
            _hitting = true;
            _hits++;
            if (sfx && glassCrack) sfx.PlayOneShot(glassCrack, 1f);
            if (sfx && thud) sfx.PlayOneShot(thud, 0.6f);
            if (mirrorCracks && crackStages.Length > 0)
            {
                mirrorCracks.enabled = true;
                var tex = crackStages[Mathf.Clamp(_hits - 1, 0, crackStages.Length - 1)];
                mirrorCracks.material.SetTexture("_BaseMap", tex);
            }
            if (_fig) _fig.Lunge(0.14f);
            _spike = 1f;
            StartCoroutine(Glitch(0.09f));
            float roll = Random.Range(-7f, 7f);
            for (float k = 0; k < 1f; k += Time.deltaTime / 0.3f) { SetRoll(roll * (1 - k)); yield return null; }
            SetRoll(0);
            _hitting = false;
            if (_hits >= hitsToBreak) StartCoroutine(Death());
        }

        private IEnumerator Death()
        {
            _dead = true;
            SetStep(Step.Busy);
            FreezePlayer(true);
            if (shards) shards.SetActive(true);
            if (mirror) mirror.verb = "brush your teeth";
            if (flicker) flicker.SetMode(FlickerLight.Mode.Off);
            foreach (var l in roomLights) if (l) { l.enabled = true; l.color = new Color(0.75f, 0.8f, 0.85f); l.intensity *= 0.55f; }
            yield return MoveEyeTo(mirrorEye, mirrorCentre, 0.7f);

            // she isn't behind you any more. look closer.
            _silence = true;
            if (_fig) { _fig.isYou = true; _fig.creepPerSecond = 0; }
            if (herReflection && herReflection.shape) herReflection.shape.gameObject.SetActive(false);
            yield return new WaitForSeconds(0.9f);
            _silence = false;
            _whisperBoost = 0f;
            _pulse = 0.7f;

            // lean in to the broken glass. it's you. you look like her.
            Vector3 e0 = EyeNow(), e1 = Vector3.Lerp(e0, mirrorCentre ? mirrorCentre.position : e0, 0.3f);
            Vector2 look = GetLook();
            for (float t = 0; t < 1f; t += Time.deltaTime / 5f)
            {
                PlaceEye(Vector3.Lerp(e0, e1, Mathf.SmoothStep(0, 1, t)), look.x, look.y);
                if (heartbeat) heartbeat.pitch = Mathf.Lerp(1.3f, 0.55f, t);
                yield return null;
            }

            // the heart stops
            _silence = true;
            if (heartbeat) heartbeat.Stop();
            if (sfx && flatline) sfx.PlayOneShot(flatline, 1f);
            yield return new WaitForSeconds(1.2f);

            // and she goes down on the tiles
            if (sfx && thud) sfx.PlayOneShot(thud, 1f);
            Vector3 from = EyeNow();
            Vector3 floor = new Vector3(from.x, 0.15f, from.z) - Quaternion.Euler(0, look.x, 0) * Vector3.forward * 0.4f;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.8f)
            {
                float e = t * t;
                PlaceEye(Vector3.Lerp(from, floor, e), look.x + 30f * e, Mathf.Lerp(look.y, -5f, e));
                SetRoll(Mathf.Lerp(0, 82f, e));
                yield return null;
            }
            yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 3f);
            yield return new WaitForSeconds(2.5f);

            // ...and you're back at the start of it. the shower isn't on yet.
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private IEnumerator MoveEyeTo(Transform eye, Transform target, float seconds)
        {
            if (!eye) yield break;
            Vector3 from = EyeNow();
            Vector2 look0 = GetLook();
            Vector3 dir = target ? target.position - eye.position : eye.forward;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            for (float t = 0; t < 1f; t += Time.deltaTime / seconds)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                PlaceEye(Vector3.Lerp(from, eye.position, e), Mathf.LerpAngle(look0.x, yaw, e), Mathf.Lerp(look0.y, pitch, e));
                yield return null;
            }
            PlaceEye(eye.position, yaw, pitch);
            var feet = eye.position - Quaternion.Euler(0, yaw, 0) * _eyeOffset;
            StandAt(feet, yaw, pitch);
        }

        // ---------------------------------------------------------------- every frame: sound + look

        private void Update()
        {
            if (Current == Step.Door && player)
            {
                var p = player.position; p.y = doorThreshold.y;
                if (Vector3.Distance(p, doorThreshold) < thresholdRadius) StartCoroutine(ChaseState.Active ? RunToKitchen() : Loop());
            }

            _spike = Mathf.MoveTowards(_spike, 0, Time.deltaTime * 0.15f);
            _pulse = Mathf.MoveTowards(_pulse, 0, Time.deltaTime * 0.05f);
            _whisperBoost = Mathf.MoveTowards(_whisperBoost, 0, Time.deltaTime * 0.02f);
            float dt = Time.deltaTime;

            if (heartbeat)
            {
                float target = _silence ? 0 : 0.06f + loop * 0.06f + _spike * 0.45f + _pulse * 0.5f;
                heartbeat.volume = Mathf.Lerp(heartbeat.volume, target, dt * 3f);
                heartbeat.pitch = Mathf.Lerp(heartbeat.pitch, 1f + _pulse * 0.6f + _spike * 0.3f, dt * 2f);
            }
            for (int i = 0; i < whispers.Length; i++)
            {
                var w = whispers[i]; if (!w) continue;
                bool on = !_silence && (i < loop || _whisperBoost > 0.05f);
                float target = on ? 0.05f + loop * 0.03f + _whisperBoost * 0.5f : 0f;
                w.volume = Mathf.Lerp(w.volume, target, dt * 1.5f);
            }
            float waterTarget = _silence ? 0f : 1f;
            if (shower) shower.mute = waterTarget < 0.5f;
            if (tap) tap.mute = waterTarget < 0.5f;
            if (drone) drone.mute = _silence;

            UpdateLook();
        }

        private void SetupLook()
        {
            if (!volume) return;
            var p = volume.profile;
            p.TryGet(out _col); p.TryGet(out _vig); p.TryGet(out _ca); p.TryGet(out _lens);
            if (_col) { _baseSat = _col.saturation.value; _baseFilter = _col.colorFilter.value; _baseExp = _col.postExposure.value; _col.saturation.overrideState = _col.colorFilter.overrideState = _col.postExposure.overrideState = true; }
            if (_vig) { _baseVig = _vig.intensity.value; _vig.intensity.overrideState = _vig.color.overrideState = true; }
            if (_ca) { _baseCa = _ca.intensity.value; _ca.intensity.overrideState = true; }
            if (_lens) { _baseLens = _lens.intensity.value; _lens.intensity.overrideState = true; }
        }

        private void UpdateLook()
        {
            float lt = Mathf.Clamp01(loop / 3f);
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * (6f + _pulse * 6f));
            if (_col)
            {
                _col.saturation.value = _baseSat - lt * 30f;
                _col.colorFilter.value = Color.Lerp(_baseFilter, new Color(0.82f, 0.92f, 0.82f), lt * 0.7f);
                _col.postExposure.value = _baseExp - lt * 0.35f;
            }
            if (_vig)
            {
                _vig.intensity.value = Mathf.Clamp01(_baseVig + lt * 0.12f + _pulse * (0.2f + 0.2f * beat) + _spike * 0.1f);
                _vig.color.value = Color.Lerp(Color.black, new Color(0.55f, 0f, 0.05f), _pulse);
            }
            if (_ca) _ca.intensity.value = Mathf.Clamp01(_baseCa + lt * 0.25f + _spike * 0.3f);
            if (_lens) _lens.intensity.value = _baseLens - _pulse * 0.2f * beat;
        }

        private static void SetColour(Renderer r, Color c)
        {
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(mpb);
        }

        // ---------------------------------------------------------------- player helpers (same as the kitchen's)

        public void FreezePlayer(bool freeze)
        {
            if (interactor) interactor.inputEnabled = !freeze;
            if (freeze)
            {
                foreach (var mb in player.GetComponents<MonoBehaviour>())
                    if (mb.enabled && mb.GetType().Namespace == "Cart315.FirstPerson") { mb.enabled = false; _frozen.Add(mb); }
                if (hud) hud.SetPrompt("");
            }
            else
            {
                foreach (var b in _frozen) if (b) b.enabled = true;
                _frozen.Clear();
            }
        }

        public void PlaceEye(Vector3 eye, float yaw, float pitch)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.position = eye - Quaternion.Euler(0, yaw, 0) * _eyeOffset;
            SetLook(yaw, pitch);
        }

        public Vector3 EyeNow() => player.position + player.rotation * _eyeOffset;

        public void StandAt(Vector3 feet, float yaw, float pitch = 0f)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.position = feet;
            SetLook(yaw, pitch);
            if (cc) cc.enabled = true;
        }

        private void SetRoll(float degrees)
        {
            if (_cam) _cam.transform.localRotation = Quaternion.Euler(0, 0, degrees);
        }

        private Component _fp;
        private System.Reflection.FieldInfo _lookField, _holderField;

        private bool FindLook()
        {
            if (_fp && _lookField != null) return true;
            foreach (var mb in player.GetComponents<MonoBehaviour>())
                if (mb.GetType().Name == "FPController") _fp = mb;
            if (!_fp) return false;
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            _lookField = _fp.GetType().GetField("_lookDirection", F);
            _holderField = _fp.GetType().GetField("_cameraHolderTransform", F);
            return _lookField != null;
        }

        public Vector2 GetLook()
        {
            if (!FindLook()) return new Vector2(player.eulerAngles.y, 0);
            return (Vector2)_lookField.GetValue(_fp);
        }

        public void SetLook(float yaw, float pitch)
        {
            player.rotation = Quaternion.Euler(0, yaw, 0);
            if (!FindLook()) return;
            _lookField.SetValue(_fp, new Vector2(yaw, pitch));
            var holder = _holderField != null ? _holderField.GetValue(_fp) as Transform : null;
            if (holder) holder.localRotation = Quaternion.Euler(-pitch, 0, 0);
        }
    }
}
