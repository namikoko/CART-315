using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PinkBackrooms
{
    /// One of the "safe" things: a diet soda, a water, a black coffee, egg whites, a rice cake, a jello.
    /// She takes one from the row, brings it up and drinks or eats it in front of you, then puts the empty
    /// down on the counter. The empties pile up along the counters as the night goes on.
    public class KitchenConsume : MonoBehaviour
    {
        public string ritualId = "drink";
        [Tooltip("First sound plays when she takes it (can opening, crinkle); the last plays while she drinks or bites.")]
        public AudioClip[] sounds = new AudioClip[0];
        [Tooltip("The row it comes from. One child is hidden per use.")]
        public Transform stock;
        [Tooltip("After this many are gone, they quietly come back.")]
        public int refillAfter = 3;

        [Header("In her hand")]
        [Tooltip("A copy of the item parented to the camera, hidden until she uses one.")]
        public GameObject held;
        [Tooltip("Drink (tilt to the mouth) or eat (bites, getting smaller).")]
        public bool drink = true;
        [Tooltip("Spots on the counters where the empties get put down.")]
        public Transform litter;
        [Tooltip("Leave the empty (can, bottle, cup) on the counter afterwards.")]
        public bool leaveEmpty = true;
        [Tooltip("How far she tips it toward her mouth (degrees).")]
        public float holdTilt = 65f;

        private static int _nextSpot;
        private static readonly Dictionary<Transform, GameObject> _placed = new Dictionary<Transform, GameObject>();
        private int _taken;
        private bool _busy;

        public void Use()
        {
            if (_busy) return;
            if (stock)
            {
                _taken++;
                if (_taken > refillAfter)
                {
                    foreach (Transform c in stock) c.gameObject.SetActive(true);
                    _taken = 1;
                }
                foreach (Transform c in stock)
                    if (c.gameObject.activeSelf) { c.gameObject.SetActive(false); break; }
            }
            StartCoroutine(Consume());
        }

        private IEnumerator Consume()
        {
            _busy = true;
            var d = KitchenDirector.Instance;
            var inter = d ? d.interactor : null;
            if (inter) inter.inputEnabled = false;
            if (d && d.hud) d.hud.SetPrompt("");
            var cam = Camera.main ? Camera.main.transform.position : transform.position;
            if (sounds.Length > 0) KitchenUtil.Play(sounds[0], cam, 0.55f);

            if (held)
            {
                var t = held.transform;
                Vector3 scale0 = t.localScale;
                // far enough from the eye that the whole thing stays in frame
                Vector3 low = new Vector3(0.06f, -0.5f, 0.42f);
                Vector3 up = drink ? new Vector3(0.02f, -0.12f, 0.38f) : new Vector3(0.0f, -0.07f, 0.3f);
                Quaternion r0 = Quaternion.Euler(0, 200, 0);
                Quaternion r1 = Quaternion.Euler(holdTilt, 200, 0);   // top tips toward her mouth
                var stages = new System.Collections.Generic.List<GameObject>();
                foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
                    if (c != t && c.name.StartsWith("Stage")) stages.Add(c.gameObject);
                stages.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                for (int i = 0; i < stages.Count; i++) stages[i].SetActive(i == 0);
                held.SetActive(true);
                yield return Move(t, low, up, r0, r1, 0.5f);
                if (drink)
                {
                    yield return new WaitForSeconds(0.25f);
                    if (sounds.Length > 1) KitchenUtil.Play(sounds[sounds.Length - 1], cam, 0.6f);
                    // a long swallow: a little lift as the can empties
                    yield return Move(t, up, up + new Vector3(0, 0.015f, 0), r1, r1 * Quaternion.Euler(20, 0, 0), 1.2f);
                    up += new Vector3(0, 0.015f, 0);
                    r1 *= Quaternion.Euler(20, 0, 0);
                }
                else
                {
                    // bring it to her mouth, bite, chew: the bite stays missing
                    for (int i = 0; i < 2; i++)
                    {
                        yield return Move(t, up, up + new Vector3(0, 0.03f, -0.14f), r1, r1, 0.22f);
                        if (sounds.Length > 1) KitchenUtil.Play(sounds[sounds.Length - 1], cam, 0.6f);
                        if (stages.Count > i + 1) { stages[i].SetActive(false); stages[i + 1].SetActive(true); }
                        else t.localScale = scale0 * (i == 0 ? 0.75f : 0.5f);
                        yield return Move(t, up + new Vector3(0, 0.03f, -0.14f), up, r1, r1, 0.3f);
                        yield return new WaitForSeconds(0.55f);
                    }
                }
                yield return Move(t, up, low, r1, r0, 0.45f);
                held.SetActive(false);

                // put the empty down on the counter
                if (leaveEmpty && litter && litter.childCount > 0)
                {
                    var spot = litter.GetChild(_nextSpot++ % litter.childCount);
                    if (_placed.TryGetValue(spot, out var old) && old) Destroy(old);
                    var empty = Instantiate(held, spot.position, spot.rotation, spot);
                    empty.transform.localScale = scale0;
                    // an eaten cup is left empty
                    foreach (Transform c in empty.GetComponentsInChildren<Transform>(true))
                        if (c.name.StartsWith("Stage")) c.gameObject.SetActive(false);
                    empty.SetActive(true);
                    _placed[spot] = empty;
                }
                t.localScale = scale0;
            }

            if (d) d.Ritual(ritualId);
            if (inter && d && d.Current < KitchenDirector.Phase.Binge && !d.Seated) inter.inputEnabled = true;
            _busy = false;
        }

        private static IEnumerator Move(Transform t, Vector3 a, Vector3 b, Quaternion ra, Quaternion rb, float dur)
        {
            for (float x = 0; x < dur; x += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, x / dur);
                t.localPosition = Vector3.Lerp(a, b, k);
                t.localRotation = Quaternion.Slerp(ra, rb, k);
                yield return null;
            }
            t.localPosition = b;
            t.localRotation = rb;
        }

        private void OnDestroy() { _placed.Clear(); _nextSpot = 0; }
    }
}
