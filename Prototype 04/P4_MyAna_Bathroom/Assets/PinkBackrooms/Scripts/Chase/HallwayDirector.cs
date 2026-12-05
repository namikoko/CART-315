using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// Upstairs. It starts as the hallway of the house and turns into a hospital the further you go.
    /// The more times she's caught you, the sooner it's a hospital. You can't go back. Her door is at the end.
    public class HallwayDirector : MonoBehaviour
    {
        public HUD hud;
        public Transform player;
        public GameObject[] house = new GameObject[0];     // per segment: the house version
        public GameObject[] hospital = new GameObject[0];  // per segment: the hospital version
        public int houseSegments = 3;
        public Transform pushWall;                         // follows behind you: no going back
        public float endZ = 40f;
        public Transform doorHinge;
        public Light doorLight;
        public GameObject anaPrefab;
        public AudioClip chaseMusic, slam, hit, roomTone, doorOpen, scream, sting, heartbeat, herStep, earRing, breath, grab;
        public Collider doorBlock;   // the door itself, solid once it's shut
        public AudioClip[] whispers = new AudioClip[0];
        public float runSpeed = 3.4f;
        [Header("The girls in the ward")]
        public Transform[] girlSpots = new Transform[0];
        public GameObject[] girlShapes = new GameObject[0];
        public Transform wardDoor;
        public float push = 0.7f;

        private AnaChaser _ana;
        private CharacterController _cc;
        private float _maxZ, _speed;
        private Vector3 _last;
        private bool _leaving, _doorOpen, _inside, _girlsUp;
        private readonly System.Collections.Generic.List<Transform> _girls = new System.Collections.Generic.List<Transform>();

        private IEnumerator Start()
        {
            // pressed Play straight in here: pretend she's already after you
            if (!ChaseState.Active) ChaseState.Active = true;
            int hf = Mathf.Max(0, houseSegments - ChaseState.Caught);
            for (int i = 0; i < house.Length; i++) if (house[i]) house[i].SetActive(i < hf);
            for (int i = 0; i < hospital.Length; i++) if (hospital[i]) hospital[i].SetActive(i >= hf);

            _cc = player ? player.GetComponent<CharacterController>() : null;
            SetRunSpeed(runSpeed);
            ChaseState.GrabCursor();
            var fx = gameObject.AddComponent<ChaseFX>();
            fx.player = player; fx.heartbeat = heartbeat; fx.herStep = herStep; fx.earRing = earRing; fx.breath = breath;
            fx.whisper = whispers.Length > 0 ? whispers[0] : null;
            _maxZ = player.position.z;
            _last = player.position;
            ChaseState.Music(chaseMusic);

            if (anaPrefab)
            {
                var a = Instantiate(anaPrefab);
                a.name = "Ana (chasing)";
                _ana = ChaseState.Ensure<AnaChaser>(a);
                _ana.player = player;
                _ana.lead = Mathf.Max(3f, 5f - ChaseState.Caught * 0.5f);
                var me = _ana.transform; _ana.onCatch = () => StartCoroutine(Caught(me));
                Vector3 from = player.position - Vector3.forward * _ana.lead; from.y = 0;
                _ana.Seed(from);
            }
            // more of her in the beds every time she's caught you
            int n = Mathf.Min(girlSpots.Length, 2 + ChaseState.Caught);
            for (int i = 0; i < n && anaPrefab; i++)
            {
                var spot = girlSpots[i]; if (!spot) continue;
                var g = Instantiate(anaPrefab);
                g.name = "Ana (in bed " + i + ")";
                var c = g.GetComponent<AnaChaser>(); if (c) c.enabled = false;
                foreach (var rd in g.GetComponentsInChildren<Renderer>(true)) if (rd.name.StartsWith("Ana IV")) rd.enabled = false;
                g.transform.SetPositionAndRotation(spot.position, spot.rotation * Quaternion.Euler(-90f, 0, 0));
                if (i < girlShapes.Length && girlShapes[i]) girlShapes[i].SetActive(false);
                _girls.Add(g.transform);
            }
            if (hud) { hud.SetPrompt(""); yield return hud.Fade(Color.black, new Color(0, 0, 0, 0), 0.35f); }
            if (hud) hud.ShowLine("keep going.");
        }

        private void Update()
        {
            if (!player || _leaving) return;
            Vector3 p = player.position;
            float moved = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(_last.x, 0, _last.z));
            _speed = Mathf.Lerp(_speed, moved / Mathf.Max(Time.deltaTime, 1e-4f), Time.deltaTime * 6f);
            _last = p;
            _maxZ = Mathf.Max(_maxZ, p.z);
            if (pushWall && !_inside) pushWall.position = new Vector3(pushWall.position.x, pushWall.position.y, _maxZ - 0.9f);
            // something at your back keeps shoving you on
            if (!_inside && _cc && _cc.enabled && _speed < 1f) _cc.Move(Vector3.forward * push * Time.deltaTime);

            if (doorLight) doorLight.intensity = Mathf.Lerp(0.6f, 2.2f, Mathf.InverseLerp(endZ - 14f, endZ, p.z));
            if (!_girlsUp && wardDoor && p.z > wardDoor.position.z - 1.0f)
            {
                _girlsUp = true;
                for (int i = 0; i < _girls.Count; i++) StartCoroutine(GetUp(_girls[i], i));
            }
            // her door opens as you get to it
            if (!_doorOpen && p.z > endZ - 2.2f) StartCoroutine(OpenDoor());
            // through it: your bedroom
            if (_doorOpen && !_inside && p.z > endZ - 0.5f) StartCoroutine(GoIn());
        }

        private IEnumerator OpenDoor()
        {
            _doorOpen = true;
            if (doorOpen) AudioSource.PlayClipAtPoint(doorOpen, doorHinge ? doorHinge.position : player.position, 0.9f);
            if (doorBlock) doorBlock.enabled = false;
            for (float t = 0; t < 0.35f && doorHinge; t += Time.deltaTime)
            {
                doorHinge.localRotation = Quaternion.Euler(0, Mathf.Lerp(0, -100f, Mathf.SmoothStep(0, 1, t / 0.35f)), 0);
                yield return null;
            }
            if (doorHinge) doorHinge.localRotation = Quaternion.Euler(0, -100f, 0);
        }

        private IEnumerator GoIn()
        {
            _inside = true;
            _leaving = true;
            if (_ana) _ana.enabled = false;
            if (hud) yield return hud.Fade(new Color(0, 0, 0, 0), Color.black, 0.2f);
            // the music keeps going: she's still right behind you until you shut your door
            ChaseState.Arrived = true;
            if (Application.CanStreamedLevelBeLoaded("Bedroom")) SceneManager.LoadScene("Bedroom");
        }

        /// Sits up, stands, comes out of the ward after you. All of it in jerks.
        private IEnumerator GetUp(Transform g, int i)
        {
            yield return new WaitForSeconds(0.25f + i * 0.45f);
            if (!g || _leaving) yield break;
            Quaternion lying = g.rotation;
            Vector3 bedFwd = lying * Vector3.up; bedFwd.y = 0; bedFwd.Normalize();          // toward the head of the bed
            Vector3 p0 = g.position;
            Vector3 aisle = new Vector3(p0.x, 0, wardDoor ? wardDoor.position.z : p0.z) ;
            Vector3 toAisle = aisle - new Vector3(p0.x, 0, p0.z);
            Vector3 stand = new Vector3(p0.x, 0, p0.z) + (toAisle.sqrMagnitude > 0.01f ? toAisle.normalized * 0.75f : Vector3.zero);
            Quaternion upright = Quaternion.LookRotation(wardDoor ? (Flat(wardDoor.position) - stand).normalized : Vector3.forward, Vector3.up);
            // jerk, jerk, jerk: up
            for (int k = 1; k <= 4; k++)
            {
                float f = k / 4f;
                g.rotation = Quaternion.Slerp(lying, upright, f);
                g.position = Vector3.Lerp(p0, stand, f * f);
                yield return new WaitForSeconds(Random.Range(0.12f, 0.22f));
            }
            // to the doorway
            Vector3 door = wardDoor ? Flat(wardDoor.position) : stand;
            while (g && Vector3.Distance(Flat(g.position), door) > 0.3f && !_leaving)
            {
                Vector3 pos = Vector3.MoveTowards(Flat(g.position), door, 0.35f);
                g.SetPositionAndRotation(pos, Quaternion.LookRotation((door - Flat(g.position)).sqrMagnitude > 1e-4f ? (door - Flat(g.position)).normalized : g.forward, Vector3.up));
                yield return new WaitForSeconds(Random.Range(0.11f, 0.2f));
            }
            if (!g || _leaving) yield break;
            // and after you, like her
            var c = ChaseState.Ensure<AnaChaser>(g.gameObject);
            c.player = player;
            c.lead = 4f + i * 1.1f;
            c.grace = 0f;
            c.onCatch = () => StartCoroutine(Caught(g));
            c.enabled = true;
            c.Seed(Flat(g.position));
        }

        /// Debug: stand at the ward door looking in, so the girls getting up can be checked. She doesn't chase.
        public void DebugWard()
        {
            if (_ana) _ana.enabled = false;
            push = 0f;
            if (pushWall) pushWall.gameObject.SetActive(false);
            if (_cc) _cc.enabled = false;
            if (player.GetComponent("FPController") is Behaviour fp) fp.enabled = false;
            player.position = new Vector3(-0.3f, 0.05f, wardDoor.position.z - 0.4f);
            player.rotation = Quaternion.Euler(0, 75f, 0);
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        private IEnumerator Caught(Transform who)
        {
            if (_leaving) yield break;
            _leaving = true;
            if (player && player.GetComponent("FPController") is Behaviour fp) fp.enabled = false;
            foreach (var gg in _girls) if (gg && gg != who) { var cc = gg.GetComponent<AnaChaser>(); if (cc) cc.enabled = false; }
            if (_ana && _ana.transform != who) _ana.enabled = false;
            yield return ChaseCaught.Run(hud, whispers, grab, scream, sting, who, Camera.main);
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
