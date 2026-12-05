using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// Runs the kitchen (level 02). You come through the mirror into a pink kitchen at 3am.
    /// The routine: diet soda, water, black coffee, rice cakes, jello, tea, the pen, sitting down and getting up too fast.
    /// After enough of it the phone on the table buzzes. "Just look" places the order. Someone knocks; nobody is there,
    /// just the bags on the doormat, and the door slams behind her.
    /// Then the binge: the Stop prompt only ever makes you eat. The mukbang eats with you, stops, looks at you,
    /// and shows you yourself from behind. Lights out. The fridge is full of wrappers, then empty, then it goes on forever.
    public class KitchenDirector : MonoBehaviour
    {
        public enum Phase { Arrive, Routine, PhoneReady, Ordered, Knocking, BagsInside, Carrying, FoodOut, Binge, Aftermath, Leaving }

        public static KitchenDirector Instance { get; private set; }

        [Header("Refs")]
        public HUD hud;
        [Tooltip("Runs instead of the routine when Ana is chasing you back out through the fridge.")]
        public KitchenChase chase;
        public Transform player;
        public PlayerInteractor interactor;
        public KitchenMood mood;

        [Header("Arrival")]
        [Tooltip("Where she stands after stepping out of the mirror (feet).")]
        public Vector3 spawnPosition;
        public float spawnYaw;

        [Header("Routine")]
        [Tooltip("How many different things she has to do before the phone buzzes.")]
        public int ritualsForPhone = 3;
        [Tooltip("If the player does nothing for this long, the phone buzzes anyway.")]
        public float phoneAnyway = 90f;
        [Tooltip("Seconds between placing the order and the knocking.")]
        public float knockDelay = 3f;

        [Header("Hunger")]
        [Tooltip("Her stomach. Plays every so often until the food comes, and the room tips a little each time.")]
        public AudioClip[] stomach = new AudioClip[0];
        public Vector2 stomachEvery = new Vector2(22f, 40f);
        [Tooltip("How dizzy she is all the time before the binge (0..1).")]
        public float hungerDizzy = 0.45f;

        [Header("Things in the room")]
        public KitchenPhone phone;
        public KitchenDoor door;
        public KitchenBags bags;
        public KitchenFridge fridge;
        public KitchenClock clock;
        public StickyNotes notes;
        public MukbangScreen mukbang;
        public ReflectionBody body;
        public FakeReflection keepsEatingReflection;
        public KitchenExit exit;
        [Tooltip("Food on the table, in the order it disappears (one piece per bite).")]
        public GameObject[] foodPieces = new GameObject[0];
        [Tooltip("Wrappers that appear around the table, two per bite (faster than she's eating).")]
        public GameObject[] wrappers = new GameObject[0];
        [Tooltip("Turned off once the binge starts: the consumables, the kettle, the phone...")]
        public Behaviour[] routineOnly = new Behaviour[0];
        [Tooltip("The pantry's rice cakes, jello and tea; swapped for junk food after the binge.")]
        public GameObject pantryStock;
        public GameObject pantryJunk;

        [Header("After: too full")]
        [Tooltip("Heavy breathing that loops after the binge.")]
        public AudioSource breathing;
        public AudioClip[] fullGroans = new AudioClip[0];
        public AudioClip[] heaves = new AudioClip[0];
        public Vector2 sickEvery = new Vector2(7f, 14f);

        [Header("Binge")]
        public int bites = 16;
        [Tooltip("Seconds between bites at the start and at the end. It gets faster and faster.")]
        public Vector2 autoBiteInterval = new Vector2(1.4f, 0.22f);

        [Header("Light + sound")]
        public Transform lightsRoot;
        public Light[] aftermathLights = new Light[0];
        public AudioSource sfx;
        public AudioSource heartbeat;
        public float heartbeatBase = 0.14f;
        public AudioSource[] ambience = new AudioSource[0];
        public AudioClip[] chews = new AudioClip[0];
        [Header("Binge sounds")]
        public AudioClip[] bingeChews = new AudioClip[0];
        public AudioClip[] swallows = new AudioClip[0];
        public AudioClip[] slurps = new AudioClip[0];
        public AudioClip[] crinkles = new AudioClip[0];
        public AudioClip[] gasps = new AudioClip[0];
        [Tooltip("When it ends: everything snaps off.")]
        public AudioClip zapSound;
        public AudioClip lightsOutSound;
        [Tooltip("Ringing in her ears when she stands up too fast.")]
        public AudioClip headRushSound;
        public AudioClip staticSound;

        public Phase Current { get; private set; } = Phase.Arrive;
        public bool Seated { get; private set; }
        /// Something is in her hands (the phone): don't let her stand up mid-way.
        public bool HandsBusy { get; set; }

        [Header("Head rush")]
        [Tooltip("Standing up only makes her dizzy if she's been sitting at least this long.")]
        public float rushAfterSitting = 20f;

        private readonly HashSet<string> _rituals = new HashSet<string>();
        private readonly List<Behaviour> _frozen = new List<Behaviour>();
        private Vector3 _eyeOffset;
        private float _spike, _idle;
        private float _nextGrowl = 12f;
        private float _nextSick = 4f;
        private AudioSource _chew;

        private void Awake() { Instance = this; }

        private IEnumerator Start()
        {
            var cam = interactor ? interactor.cam : Camera.main;
            if (cam) _eyeOffset = player.InverseTransformPoint(cam.transform.position);
            if (_eyeOffset.y < 0.5f) _eyeOffset = new Vector3(0, 1.6f, 0);
            if (ChaseState.Active && chase)
            {
                // not the routine tonight. she's behind you.
                foreach (var l in aftermathLights) if (l) l.enabled = false;
                if (hud && hud.fader) hud.fader.color = new Color(0, 0, 0, 0);
                chase.Begin();
                yield break;
            }
            foreach (var l in aftermathLights) if (l) l.enabled = false;
            if (mood) mood.hunger = hungerDizzy;

            // stepped out of the mirror: black, then the kitchen comes up out of pink
            FreezePlayer(true);
            StandAt(spawnPosition, spawnYaw);
            if (hud.fader) hud.fader.color = Color.black;
            yield return new WaitForSeconds(1.2f);
            yield return hud.Fade(Color.black, new Color(1f, 0.85f, 0.9f, 0.6f), 1.2f);
            // coming through the mirror takes it out of her: the room greys and tips before she can move
            StartCoroutine(hud.Fade(new Color(1f, 0.85f, 0.9f, 0.6f), new Color(1f, 0.85f, 0.9f, 0f), 2.5f));
            yield return HeadRush(spawnPosition, spawnYaw, 1.0f);
            FreezePlayer(false);
            Current = Phase.Routine;
        }

        private void Update()
        {
            if (heartbeat && Current != Phase.Leaving)
            {
                _spike = Mathf.MoveTowards(_spike, 0, Time.deltaTime * 0.2f);
                heartbeat.volume = Mathf.Lerp(heartbeat.volume, heartbeatBase + _spike * 0.55f, Time.deltaTime * 3f);
                heartbeat.pitch = Mathf.Lerp(heartbeat.pitch, 1f + _spike * 0.5f, Time.deltaTime * 2f);
            }
            if (Current == Phase.Routine)
            {
                _idle += Time.deltaTime;
                if (_idle > phoneAnyway && _interactions >= ritualsForPhone) PhoneReady();
            }
            // after: too full. groaning, heaving, the room swimming.
            if (Current == Phase.Aftermath && !Seated)
            {
                _nextSick -= Time.deltaTime;
                if (_nextSick <= 0)
                {
                    _nextSick = Random.Range(sickEvery.x, sickEvery.y);
                    bool heave = heaves.Length > 0 && Random.value < 0.45f;
                    if (heave)
                    {
                        if (sfx) sfx.PlayOneShot(heaves[Random.Range(0, heaves.Length)], 0.8f);
                        if (mood) mood.Heave();
                        HeartSpike(0.7f);
                    }
                    else if (fullGroans.Length > 0 && sfx)
                    {
                        sfx.PlayOneShot(fullGroans[Random.Range(0, fullGroans.Length)], 0.7f);
                        if (mood) mood.Rumble();
                    }
                }
            }
            // her stomach, until the food comes
            if (Current > Phase.Arrive && Current < Phase.Binge && stomach.Length > 0)
            {
                _nextGrowl -= Time.deltaTime;
                if (_nextGrowl <= 0)
                {
                    _nextGrowl = Random.Range(stomachEvery.x, stomachEvery.y);
                    if (sfx) sfx.PlayOneShot(stomach[Random.Range(0, stomach.Length)], 0.55f);
                    if (mood) mood.Rumble();
                    HeartSpike(0.2f);
                }
            }
        }

        // ---------------------------------------------------------------- the routine

        /// Something from the routine was done (drink, rice cake, tea, the pen, sitting...).
        public void Ritual(string id)
        {
            _idle = 0;
            if (clock) clock.Advance();
            if (Current != Phase.Routine) return;
            _rituals.Add(id);
            _interactions++;
            // the phone stays out of reach until she has done at least this many things
            if (_interactions >= ritualsForPhone)
            {
                if (phone) phone.Unlock();
                StartCoroutine(PhoneSoon());
            }
        }

        private int _interactions;

        private IEnumerator PhoneSoon()
        {
            Current = Phase.PhoneReady;
            yield return new WaitForSeconds(4f);
            PhoneReady();
        }

        private void PhoneReady()
        {
            if (Current != Phase.Routine && Current != Phase.PhoneReady) return;
            Current = Phase.PhoneReady;
            if (phone) phone.Notify();
        }

        /// She picked the phone up before it buzzed.
        public void PhoneTaken()
        {
            if (Current == Phase.Routine) Current = Phase.PhoneReady;
        }

        /// She looked at the menu: the order is placed.
        public void OrderPlaced()
        {
            Current = Phase.Ordered;
            if (notes) notes.SetStage(1);
            HeartSpike(0.4f);
            StartCoroutine(Knocking());
        }

        private IEnumerator Knocking()
        {
            yield return new WaitForSeconds(knockDelay);
            Current = Phase.Knocking;
            if (door) door.StartKnocking();
        }

        /// She opened the door: nobody out there, just the bags on the mat.
        public void DoorOpened()
        {
            Current = Phase.BagsInside;
            if (bags) bags.Appear();
            HeartSpike(0.8f);
        }

        public void BagsPickedUp()
        {
            Current = Phase.Carrying;
            if (door) door.Slam();
        }

        public void FoodOut()
        {
            Current = Phase.FoodOut;
            if (mukbang) mukbang.Play();
        }

        // ---------------------------------------------------------------- sitting

        public void Sit(KitchenSeat seat)
        {
            if (Seated) return;
            if (Current == Phase.FoodOut) { StartCoroutine(Binge(seat)); return; }
            if (Current == Phase.Binge || Current == Phase.Aftermath || Current == Phase.Leaving) return;
            StartCoroutine(SitAWhile(seat));
        }

        private IEnumerator SitDown(KitchenSeat seat)
        {
            Seated = true;
            FreezePlayer(true);
            if (body) body.sitting = true;
            Vector3 e0 = EyeNow(); Vector2 l0 = GetLook();
            float y1 = l0.x + Mathf.DeltaAngle(l0.x, seat.yaw);
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 1.1f);
                PlaceEye(Vector3.Lerp(e0, seat.eye, k), Mathf.Lerp(l0.x, y1, k), Mathf.Lerp(l0.y, seat.pitch, k));
                yield return null;
            }
        }

        private IEnumerator SitAWhile(KitchenSeat seat)
        {
            yield return SitDown(seat);
            Ritual("sit");
            yield return null;
            // she can still reach things on the table (her phone) while she sits
            var seatIt = seat.GetComponent<Interactable>();
            if (seatIt) seatIt.enabled = false;
            if (interactor) { interactor.inputEnabled = true; interactor.idlePrompt = "Press [Space] to get up"; }
            float sat = 0;
            while (true)
            {
                sat += Time.deltaTime;
                if (!HandsBusy)
                {
                    if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) break;
                    FreeLook(seat.yaw, 70, -50, 30);
                }
                yield return null;
            }
            if (interactor) { interactor.idlePrompt = ""; interactor.inputEnabled = false; }
            hud.SetPrompt("");
            yield return StandUp(seat, sat >= rushAfterSitting ? 1.0f : 0f);
            if (seatIt && Current < Phase.Binge) seatIt.enabled = true;
        }

        /// Stands her up. severity 0: just gets up. Above 0: too fast after too long, and the head rush hits.
        private IEnumerator StandUp(KitchenSeat seat, float severity)
        {
            Vector3 e0 = EyeNow(); Vector2 l0 = GetLook();
            Vector3 feet = seat.standPosition;
            Vector3 standEye = feet + Quaternion.Euler(0, seat.yaw, 0) * _eyeOffset;
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 0.9f);
                PlaceEye(Vector3.Lerp(e0, standEye, k), l0.x, Mathf.Lerp(l0.y, -8f, k));
                yield return null;
            }
            if (severity > 0) yield return HeadRush(feet, l0.x, severity);
            else StandAt(feet, GetLook().x, GetLook().y);
            if (body) body.sitting = false;
            Seated = false;
            FreezePlayer(false);
        }

        /// The edges go grey, the sound goes underwater, her ears ring, the room tips, her knees go,
        /// and for a few seconds she can't move. Then it passes.
        private IEnumerator HeadRush(Vector3 feet, float yaw, float severity)
        {
            severity = Mathf.Clamp(severity, 0.5f, 1.5f);
            Vector3 standEye = feet + Quaternion.Euler(0, yaw, 0) * _eyeOffset;
            if (mood) mood.HeadRush(severity);
            HeartSpike(0.5f + 0.3f * severity);
            if (sfx && headRushSound) sfx.PlayOneShot(headRushSound, Mathf.Clamp01(0.4f + 0.3f * severity));
            float hold = 1.2f + 1.6f * severity;
            for (float t = 0; t < hold; t += Time.deltaTime)
            {
                FreeLook(yaw, 15, -25, 10, 0.02f);
                var look = GetLook();
                float dip = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / (hold * 0.7f))) * 0.22f * severity;
                float sway = Mathf.Sin(t * 1.7f) * 0.05f * severity;
                PlaceEye(standEye + Vector3.down * dip + Quaternion.Euler(0, look.x, 0) * Vector3.right * sway, look.x, look.y);
                yield return null;
            }
            StandAt(feet, GetLook().x, GetLook().y);
        }

        // ---------------------------------------------------------------- the binge

        private IEnumerator Binge(KitchenSeat seat)
        {
            Current = Phase.Binge;
            foreach (var b in routineOnly) if (b) b.enabled = false;
            seat.GetComponent<Interactable>().enabled = false;
            if (mood) mood.hunger = 0f;
            yield return SitDown(seat);
            HeartSpike(0.6f);

            // the room speeds up with her
            var flickers = lightsRoot ? lightsRoot.GetComponentsInChildren<FlickerLight>(true) : new FlickerLight[0];
            foreach (var f in flickers) f.eventRate *= 8f;
            if (breathing) { breathing.pitch = 1.35f; breathing.volume = 0.6f; breathing.Play(); }
            if (!_chew) { _chew = gameObject.AddComponent<AudioSource>(); _chew.playOnAwake = false; _chew.spatialBlend = 0f; }
            var cam = interactor && interactor.cam ? interactor.cam.transform : Camera.main.transform;
            hud.SetPromptLoud(true);

            int total = Mathf.Max(bites, foodPieces.Length * 2);
            int piece = 0, wrapper = 0;
            yield return null;
            for (int b = 0; b < total; b++)
            {
                float k = b / (float)(total - 1);
                float interval = Mathf.Lerp(autoBiteInterval.x, autoBiteInterval.y, Mathf.Sqrt(k));
                hud.SetPrompt(StopText(k));
                float timer = 0;
                // pressing stop is a bite. not pressing it is a bite a moment later.
                // she can hardly look away: the view keeps getting dragged back down to the food.
                while (timer < interval && !(Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame))
                {
                    timer += Time.deltaTime;
                    FreeLook(seat.yaw, 30, -50, 10, 0.03f);
                    var l = GetLook();
                    float pull = Time.deltaTime * Mathf.Lerp(1.5f, 7f, k);
                    SetLook(Mathf.LerpAngle(l.x, seat.yaw, pull), Mathf.Lerp(l.y, seat.pitch - 8f, pull));
                    if (Random.value < 0.08f * k) hud.SetPrompt(StopText(k));
                    yield return null;
                }

                // grab: something off the table, straight to her mouth
                if (b % 2 == 0 && piece < foodPieces.Length)
                {
                    var g = foodPieces[piece++];
                    if (g && g.activeInHierarchy) StartCoroutine(ToMouth(g, cam));
                    Play(crinkles, 0.55f);
                }
                var chewSet = bingeChews.Length > 0 ? bingeChews : chews;
                if (chewSet.Length > 0)
                {
                    _chew.pitch = Random.Range(0.85f, 1.3f);
                    _chew.PlayOneShot(chewSet[Random.Range(0, chewSet.Length)], Mathf.Lerp(0.75f, 1f, k));
                    if (k > 0.3f) Play(chews, 0.5f * k);
                }
                if (b % 3 == 2) Play(swallows, 0.85f);
                if (Random.value < 0.2f) Play(slurps, 0.6f);
                if (Random.value < 0.25f * k) Play(gasps, 0.7f);
                for (int w = 0; w < 2 && wrapper < wrappers.Length; w++, wrapper++) if (wrappers[wrapper]) wrappers[wrapper].SetActive(true);
                if (mukbang) { mukbang.fps = Mathf.Lerp(4f, 14f, k); mukbang.Bite(); }
                if (body) body.Bite();
                if (mood) { mood.binge = Mathf.Max(mood.binge, k); mood.Bite(); }
                HeartSpike(0.4f + 0.6f * k);
                yield return null;
            }
            foreach (var f in flickers) if (f) f.eventRate /= 8f;
            if (breathing) breathing.Stop();
            hud.SetPromptLoud(false);
            // and it snaps off
            if (sfx && zapSound) sfx.PlayOneShot(zapSound, 1f);
            if (mood) { mood.Zap(); mood.binge = 0.5f; }
            if (_chew) _chew.Stop();
            HeartSpike(1f);
            hud.SetPrompt("");
            foreach (var f in foodPieces) if (f) f.SetActive(false);

            // she stops. so does the girl on the screen. then she looks at you.
            if (mukbang) mukbang.Freeze();
            yield return new WaitForSeconds(1.8f);
            if (mukbang) mukbang.Stare();
            HeartSpike(1f);
            yield return new WaitForSeconds(2.4f);
            if (sfx && staticSound) sfx.PlayOneShot(staticSound, 0.9f);
            if (mukbang) mukbang.ShowWebcam();
            yield return new WaitForSeconds(2.6f);

            // lights out
            if (sfx && lightsOutSound) sfx.PlayOneShot(lightsOutSound, 1f);
            if (hud.fader) hud.fader.color = Color.black;
            LightsOut();
            if (mukbang) mukbang.Off();
            foreach (var a in ambience) if (a) a.Stop();
            heartbeatBase = 0.3f;
            yield return new WaitForSeconds(3.5f);

            // after
            foreach (var w in wrappers) if (w) w.SetActive(true);
            if (notes) notes.SetStage(2);
            if (fridge) fridge.FillWithJunk();
            if (pantryStock) pantryStock.SetActive(false);
            if (pantryJunk) pantryJunk.SetActive(true);
            if (keepsEatingReflection) keepsEatingReflection.keepsEating = true;
            if (bags) bags.Crumple();
            foreach (var l in aftermathLights) if (l) l.enabled = true;
            if (mood) { mood.binge = 0.35f; mood.dark = 0.6f; mood.full = 1f; }
            if (breathing) { breathing.pitch = 1f; breathing.volume = 0.45f; breathing.Play(); }
            Current = Phase.Aftermath;
            yield return hud.Fade(Color.black, new Color(0, 0, 0, 0), 5f);
            heartbeatBase = 0.2f;

            hud.SetPrompt("Press [E] to get up");
            while (!LeavePressed())
            {
                FreeLook(seat.yaw, 70, -50, 30);
                yield return null;
            }
            hud.SetPrompt("");
            yield return StandUp(seat, 1.4f);    // she's been sitting through all of it
            if (exit) exit.armed = true;
        }

        private IEnumerator ToMouth(GameObject g, Transform cam)
        {
            var t = g.transform;
            Vector3 p0 = t.position, s0 = t.localScale;
            for (float x = 0; x < 0.2f; x += Time.deltaTime)
            {
                float k = x / 0.2f;
                t.position = Vector3.Lerp(p0, cam.TransformPoint(new Vector3(0, -0.07f, 0.16f)), k * k);
                t.localScale = s0 * (1f - 0.4f * k);
                yield return null;
            }
            g.SetActive(false);
            t.position = p0;
            t.localScale = s0;
        }

        private void Play(AudioClip[] set, float volume)
        {
            if (sfx && set != null && set.Length > 0) sfx.PlayOneShot(set[Random.Range(0, set.Length)], volume);
        }

        private static readonly string[] Glitches =
        {
            "Press [E] to stop", "Press [E] to st0p", "Press [E] to eat", "PRESS [E] TO STOP", "press e to stop please",
            "Press [E] to stop stop stop", "Press [E] to", "Press [E] to keep going",
        };

        /// The prompt holds together at first, then starts to come apart.
        private static string StopText(float k)
        {
            if (Random.value > k * 0.75f) return "Press [E] to stop";
            return Glitches[Random.Range(1, Glitches.Length)];
        }

        private void LightsOut()
        {
            if (!lightsRoot) return;
            foreach (var f in lightsRoot.GetComponentsInChildren<FlickerLight>(true)) f.enabled = false;
            foreach (var l in lightsRoot.GetComponentsInChildren<Light>(true)) l.enabled = false;
            // the bulbs too: FlickerLight paints them through a property block, so that has to go as well
            foreach (var r in lightsRoot.GetComponentsInChildren<Renderer>(true))
            {
                r.SetPropertyBlock(null);
                if (r.sharedMaterial && r.sharedMaterial.IsKeywordEnabled("_EMISSION")) r.material.SetColor("_EmissionColor", Color.black);
            }
        }

        // ---------------------------------------------------------------- leaving through the fridge

        public void Exit()
        {
            if (Current == Phase.Leaving) return;
            Current = Phase.Leaving;
            StartCoroutine(Leave());
        }

        private IEnumerator Leave()
        {
            FreezePlayer(true);
            yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 2.5f);
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) a.Stop();
            yield return new WaitForSeconds(1.5f);
            // the next level picks up from here once it exists; until then, it just stays dark
            if (Application.CanStreamedLevelBeLoaded("Bathroom")) SceneManager.LoadScene("Bathroom");
        }

        // ---------------------------------------------------------------- shared helpers (same as the bedroom's)

        public void HeartSpike(float amount = 1f) { _spike = Mathf.Max(_spike, amount); }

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

        public void FreeLook(float centreYaw, float yawRange, float minPitch, float maxPitch, float sensitivity = 0.06f)
        {
            var m = Mouse.current; if (m == null) return;
            var l = GetLook(); var d = m.delta.ReadValue() * sensitivity;
            float yaw = centreYaw + Mathf.Clamp(Mathf.DeltaAngle(centreYaw, l.x + d.x), -yawRange, yawRange);
            SetLook(yaw, Mathf.Clamp(l.y + d.y, minPitch, maxPitch));
        }

        public static bool LeavePressed()
        {
            var kb = Keyboard.current;
            return kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
        }
    }
}
