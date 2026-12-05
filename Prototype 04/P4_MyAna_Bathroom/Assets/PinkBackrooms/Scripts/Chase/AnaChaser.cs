using System.Collections.Generic;
using UnityEngine;

namespace PinkBackrooms
{
    /// Ana, for real this time (not just in the mirror). She follows the exact path you ran, a few frames at a time,
    /// like a bad recording. Keep running and she stays right behind you. Stop, or dawdle, and she closes in.
    public class AnaChaser : MonoBehaviour
    {
        public Transform player;
        [Tooltip("Metres behind you, along the path you ran, while you keep moving.")]
        public float lead = 5f;
        [Tooltip("How fast she closes in when you slow down (m/s).")]
        public float closeSpeed = 1.4f;
        [Tooltip("Under this speed you count as stopped (m/s).")]
        public float slowSpeed = 0.5f;
        public float catchAt = 0.7f;
        [Tooltip("She only moves this often: stop-motion.")]
        public float stepEvery = 0.16f;
        [Tooltip("Something is in her way (the fridge door). She waits, then breaks through.")]
        public bool hold;
        [Tooltip("Seconds after she appears before she starts closing in: time to see where you are.")]
        public float grace = 3f;
        [Tooltip("Played on each of her jerky steps.")]
        public AudioClip stepSound;
        public System.Action onCatch;
        private AudioSource _stepSrc;
        private Vector3 _lastPlaced;
        private float _born;

        private readonly List<Vector3> _trail = new List<Vector3>();
        private float _d, _next, _speed;
        private Vector3 _last;
        private bool _caught;

        public bool Caught => _caught;
        public float Distance => _d;

        /// Start her at a point behind you; the path from there to you counts as the path.
        public void Seed(Vector3 from)
        {
            _trail.Clear();
            var to = Feet();
            int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(from, to) / 0.1f));
            for (int i = 0; i <= n; i++) _trail.Add(Vector3.Lerp(from, to, i / (float)n));
            _d = Vector3.Distance(from, to);
            _last = to;
            _born = Time.time;
            Place();
        }

        public void Lunge(float metres) { _d = Mathf.Max(catchAt + 0.05f, _d - metres); Place(); }

        private Vector3 Feet() { var p = player ? player.position : transform.position; p.y = 0; return p; }

        private void Update()
        {
            if (!player || _caught) return;
            Vector3 f = Feet();
            float moved = Vector3.Distance(f, _last);
            _speed = Mathf.Lerp(_speed, moved / Mathf.Max(Time.deltaTime, 1e-4f), Time.deltaTime * 6f);
            _last = f;
            if (_trail.Count == 0 || Vector3.Distance(_trail[_trail.Count - 1], f) > 0.08f) _trail.Add(f);
            if (_trail.Count > 4000) _trail.RemoveRange(0, 1000);

            if (hold) _d += moved;                                   // she's stuck: you get away a little
            else if (_speed < slowSpeed && Time.time - _born > grace) _d -= closeSpeed * Time.deltaTime;
            else _d = Mathf.MoveTowards(_d, lead, 0.6f * Time.deltaTime);

            if (!hold && _d <= catchAt)
            {
                _caught = true;
                Place();
                onCatch?.Invoke();
                return;
            }
            if (Time.time >= _next)
            {
                _next = Time.time + stepEvery * Random.Range(0.7f, 1.4f);
                Place();
                // a dragging click each time she jumps forward
                if (stepSound && Vector3.Distance(transform.position, _lastPlaced) > 0.05f)
                {
                    if (!_stepSrc) { _stepSrc = gameObject.AddComponent<AudioSource>(); _stepSrc.spatialBlend = 1f; _stepSrc.minDistance = 0.6f; _stepSrc.maxDistance = 10f; }
                    _stepSrc.pitch = Random.Range(0.45f, 0.65f);
                    _stepSrc.PlayOneShot(stepSound, 0.9f);
                }
                _lastPlaced = transform.position;
            }
        }

        /// Stand on the path, _d metres back from you, facing you.
        private void Place()
        {
            Vector3 f = Feet();
            Vector3 p = f;
            float left = _d;
            Vector3 prev = f;
            for (int i = _trail.Count - 1; i >= 0 && left > 0; i--)
            {
                float seg = Vector3.Distance(prev, _trail[i]);
                if (seg >= left) { p = Vector3.Lerp(prev, _trail[i], left / Mathf.Max(seg, 1e-5f)); left = 0; break; }
                left -= seg; prev = _trail[i]; p = prev;
            }
            transform.position = p;
            Vector3 look = f - p; look.y = 0;
            if (look.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }
    }
}
