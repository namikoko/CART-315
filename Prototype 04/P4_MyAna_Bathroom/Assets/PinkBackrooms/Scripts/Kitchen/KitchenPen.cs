using System.Collections;
using UnityEngine;

namespace PinkBackrooms
{
    /// The pen is always there while she waits. Each hit softens the room for a while.
    /// After the binge it's empty: a dry click and nothing.
    public class KitchenPen : MonoBehaviour
    {
        public AudioClip inhale;
        public AudioClip cough;
        public AudioClip empty;
        public ParticleSystem exhale;   // lives on the camera
        public Light glow;
        public float glowBoost = 6f;

        private bool _busy;

        public void Hit()
        {
            var d = KitchenDirector.Instance;
            if (_busy || d == null || d.Current == KitchenDirector.Phase.Leaving) return;
            StartCoroutine(d.Current == KitchenDirector.Phase.Aftermath ? Empty(d) : Run(d));
        }

        private IEnumerator Run(KitchenDirector d)
        {
            _busy = true;
            var cam = Camera.main ? Camera.main.transform.position : transform.position;
            KitchenUtil.Play(inhale, cam, 0.7f);
            float g0 = glow ? glow.intensity : 0;
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                if (glow) glow.intensity = g0 * (1 + glowBoost * Mathf.Sin(Mathf.PI * t / 1.6f));
                yield return null;
            }
            if (glow) glow.intensity = g0;
            yield return new WaitForSeconds(0.6f);
            KitchenUtil.Play(cough, cam, 0.8f);
            if (exhale) { exhale.Play(); exhale.Emit(60); }
            if (d.mood) d.mood.AddHigh(1f);
            d.HeartSpike(0.3f);
            d.Ritual("pen");
            yield return new WaitForSeconds(2f);
            _busy = false;
        }

        private IEnumerator Empty(KitchenDirector d)
        {
            _busy = true;
            var cam = Camera.main ? Camera.main.transform.position : transform.position;
            for (int i = 0; i < 2; i++)
            {
                KitchenUtil.Play(empty, cam, 0.6f);
                yield return new WaitForSeconds(0.5f);
            }
            if (glow) glow.enabled = false;
            d.HeartSpike(0.4f);
            yield return new WaitForSeconds(1f);
            _busy = false;
        }
    }
}
