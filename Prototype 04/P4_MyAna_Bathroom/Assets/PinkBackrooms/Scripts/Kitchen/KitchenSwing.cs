using System;
using UnityEngine;

namespace PinkBackrooms
{
    /// A door on a hinge (fridge, pantry, cupboards). [E] opens and closes it.
    public class KitchenSwing : MonoBehaviour
    {
        public Transform hinge;
        [Tooltip("Hinge yaw when open, in degrees (closed is 0).")]
        public float openAngle = 100f;
        public float speed = 4f;
        public string openVerb = "open it";
        public string closeVerb = "close it";
        public AudioClip openSound, closeSound;
        [Tooltip("Optional: a light that's only on while the door is open (the fridge bulb).")]
        public Light insideLight;
        [Tooltip("Optional: counts as part of the routine the first time it's opened.")]
        public string ritualId = "";
        [Tooltip("Closes by itself once she walks away from it (like a real fridge door swinging shut).")]
        public bool autoClose = true;
        public float autoCloseDistance = 2.4f;

        public bool IsOpen { get; private set; }
        public event Action<bool> Changed;

        private Interactable _it;
        private float _angle;
        private float _lightBase;
        private float _away;

        private void Awake()
        {
            _it = GetComponent<Interactable>();
            if (_it) _it.verb = openVerb;
            if (insideLight) { _lightBase = insideLight.intensity; insideLight.enabled = false; }
        }

        public void Use() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (open == IsOpen) return;
            IsOpen = open;
            if (_it) _it.verb = open ? closeVerb : openVerb;
            var clip = open ? openSound : closeSound;
            KitchenUtil.Play(clip, transform.position, 0.6f);
            if (insideLight && open) insideLight.enabled = true;
            if (open && !string.IsNullOrEmpty(ritualId) && KitchenDirector.Instance) KitchenDirector.Instance.Ritual(ritualId);
            Changed?.Invoke(open);
        }

        private void Update()
        {
            if (!hinge) return;
            if (IsOpen && autoClose && Camera.main)
            {
                var p = Camera.main.transform.position; p.y = transform.position.y;
                _away = Vector3.Distance(p, hinge.position) > autoCloseDistance ? _away + Time.deltaTime : 0f;
                if (_away > 1.2f) { _away = 0; SetOpen(false); }
            }
            _angle = Mathf.Lerp(_angle, IsOpen ? openAngle : 0f, Time.deltaTime * speed);
            hinge.localRotation = Quaternion.Euler(0, _angle, 0);
            if (insideLight && !IsOpen && Mathf.Abs(_angle) < 3f) insideLight.enabled = false;
        }

        /// Lets the fridge brighten its bulb for the tunnel.
        public void BoostLight(float multiplier)
        {
            if (insideLight) insideLight.intensity = _lightBase * multiplier;
        }
    }
}
