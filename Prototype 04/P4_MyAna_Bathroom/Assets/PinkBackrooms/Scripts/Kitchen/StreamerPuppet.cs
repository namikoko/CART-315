using UnityEngine;

namespace PinkBackrooms
{
    /// The girl on the stream. A real little 3D person in a pink room, filmed live by a hidden camera:
    /// her right hand brings the burger to her mouth, her mouth opens wide, the burger gets smaller, she chews,
    /// she glances up at the camera between bites. At the end she stops, turns to the lens, leans in and stares.
    public class StreamerPuppet : MonoBehaviour
    {
        [Header("Her (the streamer model)")]
        public Transform model;
        [Tooltip("Direction she faces (towards the camera), in world space. Set by the builder.")]
        public Vector3 facing = Vector3.back;

        [Header("Arms (capsules, posed every frame)")]
        public Transform upperR, foreR, handR, upperL, foreL, handL;
        public Transform shoulderR, shoulderL;
        public float upperLength = 0.16f, foreLength = 0.17f, armRadius = 0.034f;

        [Header("Where the hands go")]
        public Transform restR, restL, grabL;
        [Tooltip("What she is eating, held in her right hand. It shrinks a little every bite.")]
        public Transform foodR;
        [Tooltip("A fry in her left hand, for when she stuffs with both hands.")]
        public Transform foodL;

        [Header("The stream camera")]
        public Camera streamCam;
        public float zoomFov = 17f;

        [Tooltip("1 = calm mukbang pace. The binge pushes this up.")]
        public float speed = 1f;

        private Transform _head, _mouth, _eyes;
        private Vector3 _headRest, _foodScale, _camPos;
        private Quaternion _camRot;
        private float _camFov;
        private float _biteT = -1f, _biteTL = -1f, _chew, _nextBite = 2f, _glance, _nextGlance = 4f, _blink, _nextBlink = 2.5f;
        private float _foodLeft = 1f;
        private bool _frozen, _staring;
        private float _stareT;

        private void Awake()
        {
            if (!model) return;
            var rot = Quaternion.LookRotation(facing, Vector3.up);
            // pivots built from where the parts actually are, so the face moves around the neck and the mouth opens around itself
            var head = Find("Head--");
            var neck = Find("Neck--");
            if (!head) return;
            var hb = head.GetComponent<Renderer>().bounds;
            float neckTop = neck ? neck.GetComponent<Renderer>().bounds.max.y - 0.02f : hb.min.y;
            _head = MakePivot("Head Pivot", model, new Vector3(hb.center.x, neckTop, hb.center.z), rot);
            foreach (var p in new[] { "Head--", "Hair--", "Bangs--", "HairBack--", "EyeL--", "EyeR--", "ShineL--", "ShineR--", "BlushL--", "BlushR--", "Nose--", "Mouth--" })
            {
                var t = Find(p);
                if (t) t.SetParent(_head, true);
            }
            var mouth = Find("Mouth--");
            if (mouth)
            {
                _mouth = MakePivot("Mouth Pivot", _head, mouth.GetComponent<Renderer>().bounds.center, rot);
                mouth.SetParent(_mouth, true);
            }
            var el = Find("EyeL--"); var er = Find("EyeR--");
            if (el && er)
            {
                var c = (el.GetComponent<Renderer>().bounds.center + er.GetComponent<Renderer>().bounds.center) * 0.5f;
                _eyes = MakePivot("Eyes Pivot", _head, c, rot);
                foreach (var p in new[] { "EyeL--", "EyeR--", "ShineL--", "ShineR--" }) { var t = Find(p); if (t) t.SetParent(_eyes, true); }
            }
            _headRest = _head.localPosition;
            if (foodR) _foodScale = foodR.localScale;
            if (streamCam) { _camPos = streamCam.transform.position; _camRot = streamCam.transform.rotation; _camFov = streamCam.fieldOfView; }
        }

        private Transform Find(string prefix)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(prefix)) return t;
            return null;
        }

        private static Transform MakePivot(string name, Transform parent, Vector3 worldPos, Quaternion worldRot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(worldPos, worldRot);
            return t;
        }

        /// One bite now (in sync with yours).
        public void Bite()
        {
            if (_frozen) return;
            if (_biteT < 0) _biteT = 0;
            else if (speed > 1.8f && _biteTL < 0) _biteTL = 0; // both hands once it gets bad
            _nextBite = Random.Range(2.2f, 3.4f) / speed;
        }

        public void Freeze() { _frozen = true; }

        public void Stare()
        {
            _frozen = true;
            _staring = true;
            _stareT = 0;
        }

        public void ResetCamera()
        {
            if (!streamCam) return;
            streamCam.transform.SetPositionAndRotation(_camPos, _camRot);
            streamCam.fieldOfView = _camFov;
        }

        private void Update()
        {
            if (!_head) return;
            float dt = Time.deltaTime;

            if (_staring) { UpdateStare(dt); return; }
            if (_frozen) return; // a paused stream: everything stays exactly where it was

            float sdt = dt * speed;
            // on her own she keeps eating too
            _nextBite -= sdt;
            if (_nextBite <= 0) { if (_biteT < 0) _biteT = 0; _nextBite = Random.Range(2.6f, 4f); }
            _nextGlance -= sdt;
            if (_nextGlance <= 0 && _biteT < 0) { _glance = 1.2f; _nextGlance = Random.Range(3.5f, 7f) / Mathf.Max(1f, speed * 0.6f); }
            _glance = Mathf.Max(0, _glance - dt);

            // right hand: rest -> up to the mouth -> bite -> back down
            Vector3 mouthPoint = MouthPoint();
            Vector3 handR = restR ? restR.position : Vector3.zero;
            float open = 0f;
            if (_biteT >= 0)
            {
                _biteT += sdt / 1.3f;
                float t = _biteT;
                float up = t < 0.38f ? Smooth(t / 0.38f) : t < 0.62f ? 1f : 1f - Smooth((t - 0.62f) / 0.38f);
                handR = Vector3.Lerp(handR, mouthPoint, up);
                if (t > 0.25f && t < 0.6f) open = Mathf.Sin((t - 0.25f) / 0.35f * Mathf.PI);
                if (t >= 0.5f && t - sdt / 1.3f < 0.5f) TakeBite();
                if (t >= 1f) { _biteT = -1f; _chew = 2.4f; }
            }
            Vector3 handL = restL ? restL.position : Vector3.zero;
            if (_biteTL >= 0)
            {
                _biteTL += sdt / 1.1f;
                float t = _biteTL;
                Vector3 grab = grabL ? grabL.position : handL;
                Vector3 p = t < 0.25f ? Vector3.Lerp(handL, grab, Smooth(t / 0.25f))
                    : t < 0.55f ? Vector3.Lerp(grab, mouthPoint + transformRight() * 0.02f, Smooth((t - 0.25f) / 0.3f))
                    : t < 0.7f ? mouthPoint + transformRight() * 0.02f
                    : Vector3.Lerp(mouthPoint, handL, Smooth((t - 0.7f) / 0.3f));
                handL = p;
                if (t > 0.5f && t < 0.75f) open = Mathf.Max(open, Mathf.Sin((t - 0.5f) / 0.25f * Mathf.PI));
                if (foodL) foodL.gameObject.SetActive(t > 0.22f && t < 0.62f);
                if (t >= 1f) { _biteTL = -1f; _chew = Mathf.Max(_chew, 2f); }
            }
            else if (foodL) foodL.gameObject.SetActive(false);

            // chewing: jaw going, cheeks working, little bob
            float chew = 0f;
            if (_chew > 0 && open <= 0.01f)
            {
                _chew -= sdt;
                chew = Mathf.Abs(Mathf.Sin(Time.time * 9f * Mathf.Sqrt(speed)));
            }

            // head: looks down at the food between bites, comes forward to meet the food, glances up at you
            float pitch = 14f, yaw = Mathf.Sin(Time.time * 0.7f) * 4f, roll = Mathf.Sin(Time.time * 0.45f) * 3f;
            if (_glance > 0) { pitch = Mathf.Lerp(14f, -2f, Mathf.Clamp01(Mathf.Min(_glance, 1.2f - _glance) * 5f)); yaw *= 0.3f; }
            pitch += open * -6f + chew * 2.5f;
            float lean = open * 0.025f;
            _head.localPosition = _headRest;
            _head.position += facing.normalized * lean;
            _head.localRotation = Quaternion.Euler(pitch, yaw, roll);

            if (_mouth) _mouth.localScale = new Vector3(1f - open * 0.15f + chew * 0.08f, 1f + open * 3.2f + chew * 1.3f, 1f);
            Blink(dt, 1f);

            Pose(shoulderR, upperR, foreR, this.handR, handR, true);
            Pose(shoulderL, upperL, foreL, this.handL, handL, false);
            Hold(foodR, this.handR);
            Hold(foodL, this.handL);
        }

        /// Poses both arms straight onto two points (the builder uses it for the resting pose, the snapshots for a bite).
        public void PoseArms(Vector3 right, Vector3 left)
        {
            Pose(shoulderR, upperR, foreR, handR, right, true);
            Pose(shoulderL, upperL, foreL, handL, left, false);
            Hold(foodR, handR);
            Hold(foodL, handL);
        }

        /// Where food goes to be bitten, worked out from the mouth mesh itself (works before Awake).
        public Vector3 BitePoint()
        {
            if (_mouth) return MouthPoint();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Mouth--")) return r.bounds.center + facing.normalized * 0.055f - Vector3.up * 0.03f;
            return model.position + Vector3.up * 0.5f;
        }

        /// Food sits in front of the fist, upright, facing the camera (so the bite reads).
        private void Hold(Transform food, Transform hand)
        {
            if (!food || !hand) return;
            food.position = hand.position + facing.normalized * 0.035f + Vector3.up * 0.015f;
            food.rotation = Quaternion.LookRotation(-facing.normalized, Vector3.up);
        }

        private void UpdateStare(float dt)
        {
            _stareT += dt;
            float k = Smooth(Mathf.Clamp01(_stareT / 1.4f));
            // she turns to the lens and comes close. head tilted, eyes too wide, mouth still a little open.
            Vector3 toCam = streamCam ? (streamCam.transform.position - _head.position).normalized : facing;
            var look = Quaternion.LookRotation(toCam, Vector3.up) * Quaternion.Euler(0, 0, 10f);
            _head.rotation = Quaternion.Slerp(_head.rotation, look, k);
            _head.localPosition = _headRest;
            _head.position += facing.normalized * (0.1f * k) + Vector3.up * (0.02f * k);
            if (_eyes) _eyes.localScale = new Vector3(1f + 0.25f * k, 1f + 0.6f * k, 1f);
            if (_mouth) _mouth.localScale = Vector3.Lerp(_mouth.localScale, new Vector3(0.8f, 1.8f, 1f), k);
            if (streamCam)
            {
                // the stream camera pushes in on her face
                var face = _eyes ? _eyes.position : _head.position;
                var target = Quaternion.LookRotation(face - streamCam.transform.position, Vector3.up);
                streamCam.transform.rotation = Quaternion.Slerp(_camRot, target, k);
                streamCam.fieldOfView = Mathf.Lerp(_camFov, zoomFov, Smooth(Mathf.Clamp01(_stareT / 2.2f)));
            }
        }

        private void Blink(float dt, float speedK)
        {
            if (!_eyes) return;
            _nextBlink -= dt;
            if (_nextBlink <= 0) { _blink = 0.13f; _nextBlink = Random.Range(2f, 4.5f); }
            _blink = Mathf.Max(0, _blink - dt);
            _eyes.localScale = new Vector3(1f, _blink > 0 ? 0.12f : 1f, 1f);
        }

        private void TakeBite()
        {
            if (!foodR) return;
            _foodLeft -= 0.14f;
            if (_foodLeft < 0.3f) _foodLeft = 1f; // another one. there's always another one.
            foodR.localScale = _foodScale * _foodLeft;
        }

        private Vector3 MouthPoint()
        {
            var m = _mouth ? _mouth.position : _head.position;
            return m + facing.normalized * 0.055f - Vector3.up * 0.03f;
        }

        private Vector3 transformRight() => Vector3.Cross(Vector3.up, facing.normalized);

        /// Two-bone arm: shoulder -> elbow -> hand, elbow pushed out, down and back so it bends like an arm.
        private void Pose(Transform shoulder, Transform upper, Transform fore, Transform hand, Vector3 target, bool right)
        {
            if (!shoulder || !upper || !fore) return;
            Vector3 s = shoulder.position;
            Vector3 d = target - s;
            float len = Mathf.Clamp(d.magnitude, 0.03f, upperLength + foreLength - 0.002f);
            Vector3 dir = d.normalized;
            float cosA = (upperLength * upperLength + len * len - foreLength * foreLength) / (2f * upperLength * len);
            float a = Mathf.Acos(Mathf.Clamp(cosA, -1f, 1f));
            Vector3 side = transformRight() * (right ? 1f : -1f);
            Vector3 pole = side * 0.8f - Vector3.up * 1f - facing.normalized * 0.6f;
            Vector3 n = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            Vector3 elbow = s + dir * (upperLength * Mathf.Cos(a)) + n * (upperLength * Mathf.Sin(a));
            Vector3 wrist = s + dir * len;
            Segment(upper, s, elbow);
            Segment(fore, elbow, wrist);
            if (hand)
            {
                hand.position = wrist;
                hand.rotation = Quaternion.LookRotation((wrist - elbow).normalized, -facing.normalized);
            }
        }

        private void Segment(Transform seg, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            seg.position = (a + b) * 0.5f;
            seg.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            seg.localScale = new Vector3(armRadius * 2f, Mathf.Max(d.magnitude * 0.5f + armRadius, armRadius * 2f), armRadius * 2f);
        }

        private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
