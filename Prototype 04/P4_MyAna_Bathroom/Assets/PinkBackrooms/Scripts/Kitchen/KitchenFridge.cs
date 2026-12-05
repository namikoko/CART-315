using System.Collections;
using UnityEngine;

namespace PinkBackrooms
{
    /// The fridge has three insides.
    /// Before: rows and rows of diet soda, water, black coffee and egg whites.
    /// After the binge: light leaks from around the door. Open it and it's packed with junk food,
    /// then it slams itself shut, the light gets brighter, and it creaks back open on its own: empty, no back wall,
    /// going on much too far. That's the way out.
    public class KitchenFridge : MonoBehaviour
    {
        public KitchenSwing door;
        public GameObject stock;
        [Tooltip("What's inside after the binge.")]
        public GameObject junk;
        public GameObject tunnel;
        [Tooltip("The back of the fridge and the wall behind it. Hidden when the tunnel opens.")]
        public GameObject[] backWall = new GameObject[0];
        public AudioSource hum;
        public AudioSource tunnelHum;
        public AudioClip emptySound;
        public AudioClip slamSound;
        public AudioClip creakSound;
        [Header("The way out")]
        [Tooltip("Thin glowing strips around the door edges: light leaking out from inside.")]
        public GameObject seamGlow;
        public Light seamLight;
        [Tooltip("The notes on the door change to the last set right before it opens onto the way out.")]
        public StickyNotes notes;

        public int Stage { get; private set; }
        private bool _sequence;

        private void Start()
        {
            if (door) door.Changed += OnDoor;
            if (tunnel && !ChaseState.Active) tunnel.SetActive(false);   // in the chase you're standing in it
            if (junk) junk.SetActive(false);
            if (seamGlow) seamGlow.SetActive(false);
            if (seamLight) seamLight.enabled = false;
        }

        /// After the binge: it's full of junk, and the light leaking around the door says come here.
        public void FillWithJunk()
        {
            Stage = 1;
            if (stock) stock.SetActive(false);
            if (junk) junk.SetActive(true);
            if (hum) hum.Stop();
            if (seamGlow) seamGlow.SetActive(true);
            if (seamLight) { seamLight.enabled = true; seamLight.intensity = 0.5f; }
            if (tunnelHum) { tunnelHum.volume = 0.15f; tunnelHum.Play(); }
            if (door && door.IsOpen) StartCoroutine(Sequence());
        }

        private void OnDoor(bool open)
        {
            if (Stage == 1 && open && !_sequence) StartCoroutine(Sequence());
        }

        private IEnumerator Sequence()
        {
            _sequence = true;
            var it = door.GetComponent<Interactable>();
            var d = KitchenDirector.Instance;
            // she sees it all. then it shuts on her.
            yield return new WaitForSeconds(2.4f);
            if (it) it.enabled = false;
            door.autoClose = false;
            float speed0 = door.speed;
            door.speed = 14f;
            door.SetOpen(false);
            KitchenUtil.Play(slamSound, transform.position + Vector3.up, 1f);
            if (d) d.HeartSpike(1f);
            yield return new WaitForSeconds(0.8f);
            // every note on the door changes at once, while she's looking at it
            if (notes) notes.ForceStage(3);
            if (d) d.HeartSpike(0.8f);
            yield return new WaitForSeconds(2.2f);

            // the light around the door gets brighter, the hum behind it louder
            for (float t = 0; t < 3.5f; t += Time.deltaTime)
            {
                float k = t / 3.5f;
                if (seamLight) seamLight.intensity = Mathf.Lerp(0.5f, 2.2f, k) * (0.85f + 0.15f * Mathf.Sin(t * 30f));
                if (tunnelHum) tunnelHum.volume = Mathf.Lerp(0.15f, 0.5f, k);
                yield return null;
            }

            // and it opens again by itself. empty. no back.
            Stage = 3;
            if (junk) junk.SetActive(false);
            if (tunnel) tunnel.SetActive(true);
            foreach (var g in backWall) if (g) g.SetActive(false);
            door.speed = 1.1f;
            door.SetOpen(true);
            KitchenUtil.Play(creakSound, transform.position + Vector3.up, 0.8f);
            KitchenUtil.Play(emptySound, transform.position, 0.7f);
            door.BoostLight(2.5f);
            yield return new WaitForSeconds(2.5f);
            if (seamGlow) seamGlow.SetActive(false);
            if (seamLight) seamLight.enabled = false;
            door.speed = speed0;
            if (d) d.HeartSpike(0.6f);
        }
    }
}
