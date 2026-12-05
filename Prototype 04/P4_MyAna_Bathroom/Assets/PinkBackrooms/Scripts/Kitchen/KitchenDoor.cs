using System.Collections;
using UnityEngine;

namespace PinkBackrooms
{
    /// Someone knocks, and keeps knocking until she opens the door. Nobody is there:
    /// just the bags on the doormat and the hallway light flickering. When she picks them up, the door slams shut behind her.
    public class KitchenDoor : MonoBehaviour
    {
        public Interactable it;
        public Transform hinge;
        [Tooltip("Hinge yaw when open (swings into the kitchen).")]
        public float openAngle = -95f;
        public AudioSource knockSource;
        public AudioClip[] knocks = new AudioClip[0];
        public AudioClip openSound, slamSound;
        public float knockEvery = 7f;

        private bool _knocking, _open, _slamming;
        private float _angle, _target;

        private void Awake()
        {
            if (it) it.enabled = false;
        }

        public void StartKnocking()
        {
            if (_knocking || _open) return;
            _knocking = true;
            if (it) { it.verb = "open the door"; it.enabled = true; }
            StartCoroutine(Knock());
        }

        private IEnumerator Knock()
        {
            while (_knocking)
            {
                int n = Random.Range(3, 5);
                for (int i = 0; i < n && _knocking; i++)
                {
                    if (knockSource && knocks.Length > 0) knockSource.PlayOneShot(knocks[Random.Range(0, knocks.Length)], Random.Range(0.8f, 1f));
                    yield return new WaitForSeconds(Random.Range(0.28f, 0.45f));
                }
                if (KitchenDirector.Instance) KitchenDirector.Instance.HeartSpike(0.4f);
                for (float t = 0; t < knockEvery && _knocking; t += Time.deltaTime) yield return null;
            }
        }

        public void Use()
        {
            if (!_knocking) return;
            _knocking = false;
            _open = true;
            _target = openAngle;
            if (it) it.enabled = false;
            KitchenUtil.Play(openSound, transform.position + Vector3.up, 0.7f);
            if (KitchenDirector.Instance) KitchenDirector.Instance.DoorOpened();
        }

        /// She has the bags. The door shuts behind her, hard.
        public void Slam()
        {
            if (!_open) return;
            _open = false;
            _slamming = true;
            _target = 0f;
            StartCoroutine(SlamSound());
        }

        private IEnumerator SlamSound()
        {
            yield return new WaitForSeconds(0.25f);
            KitchenUtil.Play(slamSound, transform.position + Vector3.up, 1f);
            if (KitchenDirector.Instance) KitchenDirector.Instance.HeartSpike(1f);
        }

        private void Update()
        {
            if (!hinge) return;
            _angle = Mathf.Lerp(_angle, _target, Time.deltaTime * (_slamming ? 10f : 2f));
            hinge.localRotation = Quaternion.Euler(0, _angle, 0);
        }
    }
}
