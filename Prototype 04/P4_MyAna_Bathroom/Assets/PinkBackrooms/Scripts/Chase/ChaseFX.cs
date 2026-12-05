using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PinkBackrooms
{
    /// Everything that makes the chase feel like she's right there: a heartbeat that climbs as she closes in,
    /// her steps, her whispering behind you, the edges going dark, the picture swaying and warping (dizzy),
    /// and the lights failing when she's close. Works off whichever Ana is nearest.
    public class ChaseFX : MonoBehaviour
    {
        public Transform player;
        public Transform cam;
        public AudioClip heartbeat, whisper, herStep, earRing, breath;
        [Header("Dizzy spells: short, so the run keeps going")]
        public float spellEvery = 10f;
        public float spellLength = 1.5f;
        [Range(0.2f, 1f)] public float spellSpeed = 0.55f;
        [Range(0, 1)] public float baseDizzy = 0.35f;

        private readonly List<AnaChaser> _anas = new List<AnaChaser>();
        private float _scan, _near, _lights;
        private float _spellEnd = -1f, _nextSpell, _run;
        private Component _fp; private System.Reflection.FieldInfo _speedField;
        private AudioLowPassFilter _muffle;
        private AudioSource _hb, _wh;
        private Vignette _vig; private ChromaticAberration _ca; private LensDistortion _ld; private ColorAdjustments _col;
        private float _vig0, _ca0, _ld0, _sat0, _exp0;
        private readonly Dictionary<FlickerLight, FlickerLight.Mode> _flick = new Dictionary<FlickerLight, FlickerLight.Mode>();

        private void Start()
        {
            if (!cam && Camera.main) cam = Camera.main.transform;
            _hb = gameObject.AddComponent<AudioSource>();
            _hb.clip = heartbeat; _hb.loop = true; _hb.spatialBlend = 0f; _hb.volume = 0.3f; if (heartbeat) _hb.Play();
            _wh = new GameObject("Her Whisper").AddComponent<AudioSource>();
            _wh.clip = whisper; _wh.loop = true; _wh.spatialBlend = 1f; _wh.minDistance = 0.5f; _wh.maxDistance = 6f; _wh.volume = 0f;
            if (whisper) _wh.Play();
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!v.isGlobal) continue;
                var p = v.profile;   // runtime copy: the asset isn't touched
                p.TryGet(out _vig); p.TryGet(out _ca); p.TryGet(out _ld); p.TryGet(out _col);
                break;
            }
            if (_vig) _vig0 = _vig.intensity.value;
            if (_ca) _ca0 = _ca.intensity.value;
            if (_ld) _ld0 = _ld.intensity.value;
            if (_col) { _sat0 = _col.saturation.value; _exp0 = _col.postExposure.value; }
            foreach (var f in FindObjectsByType<FlickerLight>(FindObjectsSortMode.None)) _flick[f] = f.mode;
            _fp = player ? player.GetComponent("FPController") : null;
            if (_fp) _speedField = _fp.GetType().GetField("_movementSpeed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (_speedField != null) _run = (float)_speedField.GetValue(_fp);
            var listener = FindFirstObjectByType<AudioListener>();
            if (listener) { _muffle = listener.GetComponent<AudioLowPassFilter>(); if (!_muffle) _muffle = listener.gameObject.AddComponent<AudioLowPassFilter>(); _muffle.enabled = true; _muffle.cutoffFrequency = 22000f; }
            _nextSpell = Time.time + Random.Range(4f, 7f);
        }

        private void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            if ((_scan -= dt) <= 0)
            {
                _scan = 0.5f;
                _anas.Clear();
                _anas.AddRange(FindObjectsByType<AnaChaser>(FindObjectsSortMode.None));
                foreach (var a in _anas) if (a && !a.stepSound) a.stepSound = herStep;
            }
            // nearest of them
            float d = 99f; Transform nearest = null;
            if (player)
                foreach (var a in _anas)
                {
                    if (!a || !a.isActiveAndEnabled) continue;
                    Vector3 p = a.transform.position - player.position; p.y = 0;
                    if (p.magnitude < d) { d = p.magnitude; nearest = a.transform; }
                }
            float target = Mathf.InverseLerp(6f, 1.2f, d);
            _near = Mathf.MoveTowards(_near, target, dt * 2f);
            float n = _near;

            // a dizzy spell: legs go heavy for a second and a half, and you see it and hear it
            if (Time.time >= _nextSpell && _spellEnd < Time.time)
            {
                _spellEnd = Time.time + spellLength;
                float every = Mathf.Max(5f, spellEvery - ChaseState.Caught * 1.5f) * Random.Range(0.8f, 1.2f);
                _nextSpell = _spellEnd + every;
                if (earRing && _hb) _hb.PlayOneShot(earRing, 0.55f);
                if (breath && _hb) _hb.PlayOneShot(breath, 0.9f);
            }
            float left = _spellEnd - Time.time, sp = 0f;
            if (left > 0) sp = Mathf.Clamp01((spellLength - left) / 0.2f) * Mathf.Clamp01(left / 0.45f);
            if (_speedField != null && _run > 0) _speedField.SetValue(_fp, _run * Mathf.Lerp(1f, spellSpeed, sp));
            if (_muffle) _muffle.cutoffFrequency = Mathf.Lerp(22000f, 700f, sp);

            // heart
            if (_hb) { _hb.volume = Mathf.Clamp01(Mathf.Lerp(0.3f, 1f, n) + 0.5f * sp); _hb.pitch = Mathf.Lerp(1f, 1.75f, n); }
            // her voice, right behind you
            if (_wh)
            {
                if (nearest) _wh.transform.position = nearest.position + Vector3.up * 1.5f;
                _wh.volume = n * n;
            }
            // the picture: dark edges, colour draining, warp and wobble
            float dizzy = Mathf.Max(baseDizzy, n) + 1.6f * sp;
            float swim = Mathf.Sin(t * 1.7f) * 0.5f + Mathf.Sin(t * 0.9f + 1.3f) * 0.5f;
            if (_vig) _vig.intensity.Override(Mathf.Clamp01(_vig0 + 0.05f + 0.3f * n + 0.35f * sp + 0.06f * Mathf.Sin(t * 6f * (1 + n)) * n));
            if (_ca) _ca.intensity.Override(Mathf.Clamp01(_ca0 + 0.25f * dizzy + 0.6f * n + sp));
            if (_ld) _ld.intensity.Override(Mathf.Clamp(_ld0 + swim * (0.12f + 0.3f * dizzy), -0.8f, 0.8f));
            if (_col) { _col.saturation.Override(_sat0 - 35f * n - 55f * sp); _col.postExposure.Override(_exp0 - 0.2f * n - 0.35f * sp); }
            if (cam)
            {
                float roll = Mathf.Sin(t * 2.6f) * 9f * sp + Mathf.Sin(t * 0.8f) * 3f * dizzy + (Mathf.PerlinNoise(t * 0.5f, 3.1f) - 0.5f) * 10f * dizzy + (Mathf.PerlinNoise(t * 18f, 7.7f) - 0.5f) * 4f * n;
                float pitch = Mathf.Sin(t * 0.55f + 1f) * 1.5f * dizzy + (Mathf.PerlinNoise(2.4f, t * 15f) - 0.5f) * 3f * n;
                float yaw = (Mathf.PerlinNoise(t * 0.4f, 8.8f) - 0.5f) * 5f * dizzy;
                cam.localRotation = Quaternion.Euler(pitch, yaw, roll);
            }
            // the lights give out when she's close
            if ((_lights -= dt) <= 0)
            {
                _lights = 0.3f;
                foreach (var kv in _flick)
                {
                    if (!kv.Key) continue;
                    bool close = n > 0.45f && player && Vector3.Distance(kv.Key.transform.position, player.position) < 8f;
                    kv.Key.SetMode(close ? FlickerLight.Mode.Flicker : kv.Value);
                    if (close) kv.Key.eventRate = 5f;
                }
            }
        }

        private void OnDisable()
        {
            if (cam) cam.localRotation = Quaternion.identity;
            if (_muffle) _muffle.cutoffFrequency = 22000f;
            if (_vig) _vig.intensity.Override(_vig0);
            if (_ca) _ca.intensity.Override(_ca0);
            if (_ld) _ld.intensity.Override(_ld0);
            if (_col) { _col.saturation.Override(_sat0); _col.postExposure.Override(_exp0); }
            if (_speedField != null && _run > 0) _speedField.SetValue(_fp, _run);
            if (_hb) _hb.Stop();
            if (_wh) Destroy(_wh.gameObject);
        }
    }
}
