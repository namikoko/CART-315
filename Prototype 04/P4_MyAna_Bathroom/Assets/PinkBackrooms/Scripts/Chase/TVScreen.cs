using UnityEngine;

namespace PinkBackrooms
{
    /// A screen cycling red carpet pictures, with the odd flicker.
    public class TVScreen : MonoBehaviour
    {
        public Texture2D[] frames = new Texture2D[0];
        public float every = 1.6f;
        private Material _m; private float _next; private int _i;
        private void Start() { var r = GetComponent<Renderer>(); if (r) _m = r.material; _i = Random.Range(0, Mathf.Max(1, frames.Length)); Show(); _next = Time.time + Random.Range(0f, every); }
        private void Update()
        {
            if (!_m || frames.Length == 0) return;
            if (Time.time > _next) { _next = Time.time + every * Random.Range(0.6f, 1.4f); _i = (_i + 1) % frames.Length; Show(); }
            float fl = Random.value < 0.04f ? 0.2f : 1f;
            _m.SetColor("_EmissionColor", Color.white * 1.3f * fl);
        }
        private void Show() { if (frames.Length > 0) { _m.SetTexture("_BaseMap", frames[_i]); _m.SetTexture("_EmissionMap", frames[_i]); } }
    }
}
