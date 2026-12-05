using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PinkBackrooms
{
    /// The kitchen's look right now, on top of the base post-processing. One script owns the camera tilt and the
    /// ear muffle so nothing fights over them.
    /// High: after a hit of the pen (same as the bedroom). Dizzy: the head rush when she stands up.
    /// Hunger: a constant low sway and pressure at the edges while she hasn't eaten; a stomach growl tips it further for a moment.
    /// Binge: the tunnel closing in while she eats. Dark: the washed-out after.
    public class KitchenMood : MonoBehaviour
    {
        public Volume volume;
        public Transform cam;
        public AudioLowPassFilter earMuffle;
        public float wearOff = 75f;
        public float maxHigh = 2.2f;

        [Header("Live")]
        [Range(0, 3)] public float high;
        [Range(0, 1.5f)] public float dizzy;
        [Range(0, 1)] public float binge;
        [Range(0, 1)] public float dark;
        [Range(0, 1)] public float hunger;
        [Tooltip("After the binge: too full. Heavy, slow, sick, the room bulging and tilting.")]
        [Range(0, 1)] public float full;

        private ColorAdjustments _col; private Bloom _bloom; private ChromaticAberration _ca;
        private LensDistortion _lens; private Vignette _vig; private FilmGrain _grain;
        private float _sat, _exp, _bloomI, _caI, _lensI, _vigI, _grainI; private Color _filter;
        private float _rise, _rush, _rushPeak, _rushTime, _tiltSeed, _rumble, _heave, _bite, _zap;
        private Component _fp; private System.Reflection.FieldInfo _speedField; private float _speed;

        private void Start()
        {
            if (volume)
            {
                var p = volume.profile; // runtime copy
                p.TryGet(out _col); p.TryGet(out _bloom); p.TryGet(out _ca); p.TryGet(out _lens); p.TryGet(out _vig); p.TryGet(out _grain);
                if (_col) { _sat = _col.saturation.value; _exp = _col.postExposure.value; _filter = _col.colorFilter.value; }
                if (_bloom) _bloomI = _bloom.intensity.value;
                if (_ca) _caI = _ca.intensity.value;
                if (_lens) _lensI = _lens.intensity.value;
                if (_vig) _vigI = _vig.intensity.value;
                if (_grain) _grainI = _grain.intensity.value;
            }
            var d = KitchenDirector.Instance;
            if (d && d.player)
                foreach (var mb in d.player.GetComponents<MonoBehaviour>())
                    if (mb.GetType().Name == "FPController")
                    {
                        _fp = mb;
                        _speedField = mb.GetType().GetField("_movementSpeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (_speedField != null) _speed = (float)_speedField.GetValue(mb);
                    }
        }

        public void AddHigh(float amount = 1f) { _rise += amount; }

        /// Her stomach growled: the room swims a bit more for a few seconds.
        public void Rumble() { _rumble = 1f; }

        /// She heaves: the view lurches down and the edges close in for a second.
        public void Heave() { _heave = 1f; }

        /// A bite during the binge: the head jerks down toward the food, the picture punches in.
        public void Bite() { _bite = 1f; }

        /// The binge snapping off: a white-pink flash, the picture tearing sideways, then it drains.
        public void Zap() { _zap = 1f; }

        /// Stood up too fast. Peaks almost at once and drains over a few seconds.
        public void HeadRush(float severity)
        {
            _rushPeak = severity;
            _rushTime = 0;
            _rush = 1;
            _tiltSeed = Random.Range(0f, 10f);
        }

        private void Update()
        {
            float dt = Time.deltaTime, t = Time.time;

            float take = Mathf.Min(_rise, dt * 0.35f);
            _rise -= take; high = Mathf.Min(maxHigh, high + take);
            high = Mathf.MoveTowards(high, 0, dt / wearOff);

            if (_rush > 0)
            {
                _rushTime += dt;
                // in fast (0.4 s), hold, then drain
                float hold = 1.2f + 1.6f * _rushPeak;
                float k = _rushTime < 0.4f ? _rushTime / 0.4f : (_rushTime < hold ? 1f : Mathf.Max(0, 1 - (_rushTime - hold) / 2.5f));
                dizzy = k * _rushPeak;
                if (_rushTime > hold + 2.5f) _rush = 0;
            }

            _rumble = Mathf.MoveTowards(_rumble, 0, dt / 3.5f);
            _heave = Mathf.MoveTowards(_heave, 0, dt / 1.4f);
            _bite = Mathf.MoveTowards(_bite, 0, dt * 4f);
            float bk = _bite * _bite;
            _zap = Mathf.MoveTowards(_zap, 0, dt / 0.8f);
            float zp = _zap * _zap;
            float hv = Mathf.Sin(Mathf.Clamp01(_heave) * Mathf.PI);      // up and back down
            float fu = full;
            float bulge = Mathf.Sin(t * 0.8f) * 0.5f + Mathf.Sin(t * 0.37f + 2f) * 0.5f;
            float hu = Mathf.Clamp01(hunger + 0.6f * _rumble);
            float h = Mathf.Clamp01(high), hh = high, z = Mathf.Clamp01(dizzy);
            float breathe = Mathf.Sin(t * 0.55f) * 0.5f + Mathf.Sin(t * 0.23f + 1.3f) * 0.5f;
            float chew = Mathf.Abs(Mathf.Sin(t * 3.2f));

            if (_col)
            {
                _col.saturation.Override(Mathf.Max(-100f, _sat + 38f * h - 100f * z + 25f * binge - 30f * dark - 12f * hu));
                _col.postExposure.Override(_exp + 0.35f * h - 3.4f * z * z - 0.7f * dark);
                _col.colorFilter.Override(Color.Lerp(Color.Lerp(_filter, new Color(1f, 0.82f, 0.9f), h * 0.6f), new Color(0.75f, 0.85f, 0.95f), dark * 0.5f));
                _col.hueShift.Override(Mathf.Sin(t * 0.3f) * 6f * Mathf.Clamp01(hh - 1f) + Mathf.Sin(t * 0.13f) * 22f * fu);
                // the bite flash is kept small so the prompt stays readable; the zap is the big one
                _col.postExposure.Override(_col.postExposure.value - 0.9f * hv + 0.15f * bk + 2.2f * zp);
                _col.colorFilter.Override(Color.Lerp(_col.colorFilter.value, new Color(1f, 0.55f, 0.6f), 0.5f * bk * binge));
            }
            if (_bloom) _bloom.intensity.Override(_bloomI + 2.2f * h);
            float swim = Mathf.Sin(t * 2.3f) * 0.5f + Mathf.Sin(t * 1.1f + 0.7f) * 0.5f;
            if (_ca) _ca.intensity.Override(Mathf.Clamp01(_caI + 0.35f * h * (0.6f + 0.4f * breathe) + 0.9f * z + 0.4f * binge + 0.15f * hu + 0.35f * fu + 0.4f * hv + 0.5f * bk + zp));
            if (_lens) _lens.intensity.Override(Mathf.Clamp(_lensI + 0.28f * hh * breathe - 0.1f * h - 0.25f * binge * chew - 0.35f * z + 0.3f * z * swim + 0.1f * hu * breathe + 0.3f * fu * bulge - 0.4f * bk * binge + (Random.value - 0.5f) * 1.2f * zp, -0.9f, 0.9f));
            if (_vig) _vig.intensity.Override(Mathf.Clamp01(Mathf.Lerp(_vigI, 0.25f, h) + 0.8f * z + 0.35f * binge + 0.12f * hu + 0.2f * fu + 0.45f * hv));
            if (_grain) _grain.intensity.Override(Mathf.Clamp01(Mathf.Lerp(_grainI, 0.2f, h) + 0.3f * dark));

            if (cam)
            {
                float roll = Mathf.Sin(t * 0.5f) * 3.5f * hh + (Mathf.PerlinNoise(_tiltSeed, t * 0.6f) - 0.5f) * 40f * z + Mathf.Sin(t * 1.3f) * 6f * z
                             + (Mathf.PerlinNoise(t * 0.22f, 3.7f) - 0.5f) * 7f * hu
                             + (Mathf.Sin(t * 0.45f) * 6f + (Mathf.PerlinNoise(t * 0.3f, 9.1f) - 0.5f) * 10f) * fu
                             + (Mathf.PerlinNoise(t * 14f, 1.3f) - 0.5f) * 9f * binge * binge + (Random.value - 0.5f) * 6f * bk
                             + (Random.value - 0.5f) * 14f * zp;
                float pitch = Mathf.Sin(t * 0.37f) * 1.2f * hh + (Mathf.PerlinNoise(t * 0.5f, _tiltSeed) - 0.5f) * 14f * z
                              + (Mathf.PerlinNoise(5.1f, t * 0.18f) - 0.5f) * 2.5f * hu
                              + 22f * hv + Mathf.Sin(t * 0.6f) * 2.5f * fu
                              + 16f * bk + (Mathf.PerlinNoise(2.2f, t * 12f) - 0.5f) * 6f * binge * binge;
                cam.localRotation = Quaternion.Euler(pitch, 0, roll);
            }
            if (earMuffle) earMuffle.cutoffFrequency = Mathf.Min(Mathf.Lerp(22000f, 1400f, h), Mathf.Lerp(22000f, 300f, z));
            if (_fp && _speedField != null) _speedField.SetValue(_fp, _speed * Mathf.Lerp(1f, 0.6f, h) * Mathf.Lerp(1f, 0.45f, fu));
        }
    }
}
