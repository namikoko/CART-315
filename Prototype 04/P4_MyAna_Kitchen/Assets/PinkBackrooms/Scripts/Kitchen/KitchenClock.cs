using System.Collections;
using UnityEngine;

namespace PinkBackrooms
{
    /// Time only moves when she does something. It starts at 3:14.
    public class KitchenClock : MonoBehaviour
    {
        public Transform hourHand, minuteHand;
        public AudioClip tick;
        [Tooltip("Minutes that pass per ritual.")]
        public float minutesPerRitual = 23f;

        private float _minutes = 3 * 60 + 14;

        private void Start() { Apply(_minutes); }

        public void Advance() { StartCoroutine(Move(_minutes + minutesPerRitual)); }

        private IEnumerator Move(float to)
        {
            float from = _minutes;
            _minutes = to;
            for (int i = 1; i <= 4; i++)
            {
                Apply(Mathf.Lerp(from, to, i / 4f));
                KitchenUtil.Play(tick, transform.position, 0.35f);
                yield return new WaitForSeconds(0.12f);
            }
        }

        private void Apply(float minutes)
        {
            // hands rotate around the clock's local Z, clockwise as seen from the front
            if (minuteHand) minuteHand.localRotation = Quaternion.Euler(0, 0, -(minutes % 60f) * 6f);
            if (hourHand) hourHand.localRotation = Quaternion.Euler(0, 0, -((minutes / 60f) % 12f) * 30f);
        }
    }
}
