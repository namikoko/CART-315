using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PinkBackrooms
{
    /// The delivery: bags on the doormat, carried to the table, emptied out onto it one thing at a time,
    /// and then she sits down in front of it.
    public class KitchenBags : MonoBehaviour
    {
        [Tooltip("The bags on the doormat (has the 'pick up the bags' Interactable).")]
        public GameObject onFloor;
        [Tooltip("The bags in her hands, parented to the camera.")]
        public GameObject inHands;
        [Tooltip("Everything that comes out of the bags. Each direct child is laid out on its own.")]
        public GameObject spread;
        [Tooltip("The torn-open bags left next to the table.")]
        public GameObject emptyBags;
        public AudioClip rustle;
        [Tooltip("The table: get within this distance of it to put the bags down.")]
        public Transform table;
        public float putDownDistance = 1.9f;
        [Tooltip("Where she sits to eat.")]
        public KitchenSeat seat;

        private bool _carrying;

        private void Awake()
        {
            if (onFloor) onFloor.SetActive(false);
            if (inHands) inHands.SetActive(false);
            if (spread) spread.SetActive(false);
            if (emptyBags) emptyBags.SetActive(false);
        }

        public void Appear()
        {
            if (onFloor) onFloor.SetActive(true);
        }

        public void PickUp()
        {
            if (onFloor) onFloor.SetActive(false);
            if (inHands) inHands.SetActive(true);
            KitchenUtil.Play(rustle, Camera.main ? Camera.main.transform.position : transform.position, 0.7f);
            _carrying = true;
            var d = KitchenDirector.Instance;
            if (d) { d.BagsPickedUp(); if (d.interactor) d.interactor.inputEnabled = false; }
        }

        private void Update()
        {
            if (!_carrying) return;
            var d = KitchenDirector.Instance;
            if (!d || !table) return;
            var p = d.player.position; p.y = table.position.y;
            bool near = Vector3.Distance(p, table.position) < putDownDistance;
            d.hud.SetPrompt(near ? "Press [E] to place the food" : "");
            var kb = Keyboard.current;
            if (near && kb != null && kb.eKey.wasPressedThisFrame)
            {
                _carrying = false;
                StartCoroutine(Unpack(d));
            }
        }

        private IEnumerator Unpack(KitchenDirector d)
        {
            d.hud.SetPrompt("");
            d.FreezePlayer(true);
            if (inHands) inHands.SetActive(false);
            if (emptyBags) emptyBags.SetActive(true);
            KitchenUtil.Play(rustle, table.position, 0.8f);

            // look down at the table
            Vector2 l0 = d.GetLook();
            Vector3 eye = d.EyeNow();
            var to = table.position + Vector3.up * 0.75f - eye;
            float yaw1 = l0.x + Mathf.DeltaAngle(l0.x, Quaternion.LookRotation(new Vector3(to.x, 0, to.z)).eulerAngles.y);
            float pitch1 = -Mathf.Atan2(eye.y - (table.position.y + 0.75f), new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 0.8f);
                d.SetLook(Mathf.Lerp(l0.x, yaw1, k), Mathf.Lerp(l0.y, pitch1, k));
                yield return null;
            }

            // everything comes out, one thing at a time, dropped onto the table
            if (spread)
            {
                spread.SetActive(true);
                var items = new Transform[spread.transform.childCount];
                for (int i = 0; i < items.Length; i++) { items[i] = spread.transform.GetChild(i); items[i].gameObject.SetActive(false); }
                for (int i = 0; i < items.Length; i++)
                {
                    var it = items[i];
                    Vector3 rest = it.localPosition;
                    it.gameObject.SetActive(true);
                    for (float t = 0; t < 0.16f; t += Time.deltaTime)
                    {
                        it.localPosition = rest + Vector3.up * 0.2f * (1 - t / 0.16f);
                        yield return null;
                    }
                    it.localPosition = rest;
                    if (i % 2 == 0) KitchenUtil.Play(rustle, it.position, 0.35f);
                    yield return new WaitForSeconds(0.2f);
                }
            }

            d.FoodOut();
            yield return new WaitForSeconds(0.8f);
            // and she sits down in front of it
            if (seat) d.Sit(seat);
        }

        /// After: the empty bags get squashed flat.
        public void Crumple()
        {
            if (emptyBags) emptyBags.transform.localScale = new Vector3(1.2f, 0.35f, 1.1f);
        }
    }
}
