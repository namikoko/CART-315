using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// The kitchen while Ana is after you. You come back out through the fridge, she follows.
    /// Close the fridge on her: she smashes it open. The stairs in the corner are open now. Go.
    public class KitchenChase : MonoBehaviour
    {
        public HUD hud;
        public Transform player;
        public KitchenFridge fridge;
        public KitchenSwing fridgeDoor;
        public Transform tunnelDeep;        // far inside the fridge tunnel
        public GameObject anaPrefab;
        public Collider stairsBlocker;
        public Transform stairsEntry;       // walk into the archway here
        public float stairsRadius = 0.9f;
        public AudioClip chaseMusic, smash, crash, scream, sting, heartbeat, herStep, earRing, breath, grab;
        public AudioClip[] whispers = new AudioClip[0];
        public float runSpeed = 3.4f;

        private AnaChaser _ana;
        private bool _active, _leaving, _smashed;
        private float _holdFor;
        private Vector3 _start;
        private Transform _frontDoor;
        private float _yaw;
        private static float yaw0(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        public void Begin()
        {
            _active = true;
            var d = KitchenDirector.Instance;
            // the fridge is how you got here: open, no back, the tunnel behind it
            if (fridge)
            {
                if (fridge.tunnel) fridge.tunnel.SetActive(true);
                foreach (var b in fridge.backWall) if (b) b.SetActive(false);
                if (fridge.stock) fridge.stock.SetActive(false);
            }
            if (fridgeDoor) { fridgeDoor.ritualId = ""; fridgeDoor.autoClose = false; fridgeDoor.SetOpen(true); }
            // the whole fridge is the thing to close, not just the edge of its door
            if (fridge && fridgeDoor)
            {
                var z = new GameObject("Close The Fridge (chase)");
                z.transform.SetParent(fridge.transform, false);
                z.transform.localPosition = new Vector3(0, 0.95f, -0.25f);
                var bc = z.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1.3f, 1.95f, 1.0f);
                _closeIt = z.AddComponent<Interactable>();
                _closeIt.verb = "close the fridge"; _closeIt.countsTowardMirror = false; _closeIt.lines = new string[0];
                _closeIt.onInteract.AddListener(CloseFridge);
            }
            if (stairsBlocker) stairsBlocker.enabled = false;
            // the front door: the way out, into the corridor (the kitchen just keeps going)
            if (d && d.door && d.door.hinge)
            {
                _frontDoor = d.door.hinge.parent;
                var threshold = _frontDoor.Find("Threshold (can't leave)");
                if (threshold) threshold.gameObject.SetActive(false);   // in the chase you can leave
                // the little hall outside had no floor to stand on: give it one
                var hallFloor = GameObject.Find("Hall Floor");
                if (hallFloor && !hallFloor.GetComponent<Collider>()) hallFloor.AddComponent<BoxCollider>();
                foreach (var i in d.door.GetComponentsInChildren<Interactable>(true)) i.enabled = false;
                d.door.enabled = false;
                StartCoroutine(BurstOpen(d.door.hinge));
            }
            foreach (var ex in FindObjectsByType<KitchenExit>(FindObjectsSortMode.None)) ex.armed = false;

            // you, running out of the tunnel, toward the kitchen
            Vector3 fridgeFront = fridge ? fridge.transform.position : Vector3.zero;
            Vector3 deep = tunnelDeep ? tunnelDeep.position : fridgeFront + Vector3.forward * 9f;
            Vector3 dir = fridgeFront - deep; dir.y = 0; dir.Normalize();
            Vector3 start = deep; start.y = 0.1f;   // on the tunnel floor, head clear of its low ceiling
            _start = start; _yaw = yaw0(dir);
            float yaw = _yaw;
            if (d) d.StandAt(start, yaw, 0f);
            // the after-binge dizziness slows your legs: not now. the dizziness is on the screen instead.
            if (d && d.mood) d.mood.enabled = false;
            SetRunSpeed(runSpeed);
            // you can jump over the low stuff (Space)
            if (player && player.GetComponent("FPJumping") is Behaviour jump) jump.enabled = true;
            ChaseState.GrabCursor();
            var fx = gameObject.AddComponent<ChaseFX>();
            fx.player = player; fx.heartbeat = heartbeat; fx.herStep = herStep; fx.earRing = earRing; fx.breath = breath;
            fx.whisper = whispers.Length > 0 ? whispers[0] : null;

            // she's in the tunnel behind you. closer every time she's caught you.
            if (anaPrefab)
            {
                var a = Instantiate(anaPrefab);
                a.name = "Ana (chasing)";
                _ana = ChaseState.Ensure<AnaChaser>(a);
                _ana.player = player;
                _ana.lead = Mathf.Max(3.5f, 6.5f - ChaseState.Caught * 0.75f);   // starts further back: it builds
                _ana.onCatch = () => StartCoroutine(Caught());
                Vector3 from = start - dir * _ana.lead; from.y = 0;
                _ana.Seed(from);
            }
            var mus = ChaseState.Music(chaseMusic);
            if (mus) StartCoroutine(BuildUp(mus));
            fx.baseDizzy = 0.15f;
            if (hud) { hud.ShowLine(ChaseState.Caught == 0 ? "RUN." : "RUN. don't stop."); hud.SetPrompt(""); }
            if (d) d.HeartSpike(1f);
        }

        private void Update()
        {
            if (!_active || _leaving) return;
            ChaseState.KeepCursor();
            // safety net: never fall out of the world
            if (player && player.position.y < -1.5f)
            {
                var d = KitchenDirector.Instance;
                if (d) d.StandAt(_start, _yaw, 0f);
                if (_ana) _ana.Seed(new Vector3(_start.x, 0, _start.z) - new Vector3(Mathf.Sin(_yaw * Mathf.Deg2Rad), 0, Mathf.Cos(_yaw * Mathf.Deg2Rad)) * _ana.lead);
                return;
            }
            // [E] near the fridge, facing it, slams it shut (no need to aim at the door's edge)
            if (fridgeDoor && fridge)
            {
                if (_closeIt) _closeIt.enabled = fridgeDoor.IsOpen;
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (fridgeDoor.IsOpen && kb != null && kb.eKey.wasPressedThisFrame && player)
                {
                    Vector3 to = fridge.transform.position - player.position; to.y = 0;
                    var cam = Camera.main;
                    Vector3 look = cam ? cam.transform.forward : player.forward; look.y = 0;
                    if (to.magnitude < 2.4f && Vector3.Dot(to.normalized, look.normalized) > 0.2f) CloseFridge();
                }
            }
            // shut the fridge on her: she's stuck behind the door... for a second
            if (_ana && fridge && fridgeDoor && !_smashed)
            {
                Vector3 local = fridge.transform.InverseTransformPoint(_ana.transform.position);
                bool behindDoor = local.z > -0.2f;
                if (!fridgeDoor.IsOpen && behindDoor)
                {
                    _ana.hold = true;
                    _holdFor += Time.deltaTime;
                    if (_holdFor > 0.35f && _holdFor - Time.deltaTime <= 0.35f && smash) AudioSource.PlayClipAtPoint(smash, fridge.transform.position + Vector3.up, 1f);
                    if (_holdFor > 1.3f) StartCoroutine(Smash());
                }
            }
            // through the front door: into the corridor
            if (_frontDoor && player)
            {
                Vector3 lp = _frontDoor.InverseTransformPoint(player.position);
                // run at it and it flies open, even if it hasn't yet
                if (!_doorBurst && lp.z < 2.2f && Mathf.Abs(lp.x) < 1.6f) { _doorBurst = true; StopCoroutine(nameof(BurstOpen)); StartCoroutine(BurstNow(KitchenDirector.Instance.door.hinge)); }
                if (lp.z < -0.1f && Mathf.Abs(lp.x) < 0.9f) { StartCoroutine(ToHallway()); return; }
            }
            // into the stairwell: the house goes on, and it isn't the house any more
            if (stairsEntry && player)
            {
                Vector3 p = player.position, s = stairsEntry.position; p.y = s.y = 0;
                if (Vector3.Distance(p, s) < stairsRadius) StartCoroutine(ToHallway());
            }
        }

        private IEnumerator Smash()
        {
            _smashed = true;
            var d = KitchenDirector.Instance;
            if (crash) AudioSource.PlayClipAtPoint(crash, fridge.transform.position + Vector3.up, 1f);
            if (smash) AudioSource.PlayClipAtPoint(smash, fridge.transform.position + Vector3.up, 1f);
            float s0 = fridgeDoor.speed;
            fridgeDoor.speed = 25f;
            fridgeDoor.SetOpen(true);
            var it = fridgeDoor.GetComponent<Interactable>(); if (it) it.enabled = false;
            if (d) d.HeartSpike(1f);
            if (hud) StartCoroutine(hud.Fade(new Color(0.6f, 0, 0, 0.45f), new Color(0.6f, 0, 0, 0f), 0.5f));
            _ana.hold = false;
            _ana.Lunge(1.2f);
            yield return new WaitForSeconds(0.5f);
            fridgeDoor.speed = s0;
        }

        private IEnumerator Caught()
        {
            if (_leaving) yield break;
            _leaving = true;
            var d = KitchenDirector.Instance;
            if (d) d.FreezePlayer(true);
            yield return ChaseCaught.Run(hud, whispers, grab, scream, sting, _ana ? _ana.transform : null, Camera.main);
        }

        private IEnumerator ToHallway()
        {
            _leaving = true;
            if (_ana) _ana.enabled = false;
            if (hud) yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 0.3f);
            if (Application.CanStreamedLevelBeLoaded("Hallway")) SceneManager.LoadScene("Hallway");
        }

        /// A few seconds in, the front door bangs open on its own, light behind it.
        private Interactable _closeIt;
        private void CloseFridge() { if (fridgeDoor && fridgeDoor.IsOpen) fridgeDoor.SetOpen(false); }

        private bool _doorBurst;
        private IEnumerator BurstOpen(Transform hinge)
        {
            yield return new WaitForSeconds(2.5f);
            if (_doorBurst) yield break;
            _doorBurst = true;
            yield return BurstNow(hinge);
        }
        private IEnumerator BurstNow(Transform hinge)
        {
            if (!hinge || hinge.localEulerAngles.y > 200f) yield break;   // already open
            var l = new GameObject("Door Light").AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.75f); l.intensity = 2.2f; l.range = 4f;
            l.transform.position = hinge.parent.position + hinge.parent.forward * 0.6f + Vector3.up * 1.4f;
            if (smash) AudioSource.PlayClipAtPoint(smash, hinge.position + Vector3.up, 1f);
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { hinge.localRotation = Quaternion.Euler(0, Mathf.Lerp(0, -100f, t / 0.25f), 0); yield return null; }
            hinge.localRotation = Quaternion.Euler(0, -100f, 0);
            if (hud) hud.ShowLine("the door. GO.");
        }

        /// It starts quieter and climbs back up while you run.
        private IEnumerator BuildUp(AudioSource m)
        {
            float target = m.volume;
            for (float t = 0; t < 12f && m; t += Time.deltaTime) { m.volume = Mathf.Lerp(target * 0.45f, target, t / 12f); yield return null; }
            if (m) m.volume = target;
        }

        private void SetRunSpeed(float v)
        {
            var c = player ? player.GetComponent("FPController") : null;
            if (!c) return;
            var f = c.GetType().GetField("_movementSpeed", BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) f.SetValue(c, v);
        }
    }
}
