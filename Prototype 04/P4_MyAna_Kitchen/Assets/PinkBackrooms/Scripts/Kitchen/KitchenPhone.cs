using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PinkBackrooms
{
    /// Her phone, face up on the table. When it buzzes it lights up, pulses and rattles against the table.
    /// "Just look": she picks it up and holds it in front of her face. "craving something?" opens a cart that's
    /// already full. Just looking again places the order. She watches "on its way" for a moment and puts it back down.
    public class KitchenPhone : MonoBehaviour
    {
        public Renderer screen;
        public Texture lockScreen, notification, cart, ordered;
        public Light glow;
        public AudioClip buzz;
        public float buzzEvery = 18f;
        [Header("In her hand")]
        public Vector3 holdPosition = new Vector3(0f, -0.02f, 0.21f);
        public Vector3 holdRotation = new Vector3(-90f, 0f, 0f);

        private Interactable _it;
        private int _step;
        private bool _waiting, _busy;
        private float _glowBase;
        private Vector3 _rest;

        private void Awake()
        {
            // out of reach until she has done a few things first (Unlock); after that, standing or sitting
            _it = GetComponent<Interactable>();
            if (_it) { _it.verb = "look at phone"; _it.enabled = false; }
        }

        /// Enough of the routine is done: the phone can be picked up now.
        public void Unlock()
        {
            if (_step > 0) return;
            if (_it) { _it.verb = "look at phone"; _it.enabled = true; }
        }

        private void Start()
        {
            KitchenUtil.SetScreen(screen, lockScreen, 0.2f);
            if (glow) { _glowBase = glow.intensity; glow.enabled = false; }
            _rest = transform.localPosition;
        }

        private void Update()
        {
            // pulse while it's waiting for her
            if (glow && glow.enabled && _waiting && _step == 0)
                glow.intensity = _glowBase * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 2.6f)));
        }

        public void Notify()
        {
            if (_waiting || _step > 0) return;
            _waiting = true;
            KitchenUtil.SetScreen(screen, notification, 0.45f);
            if (glow) glow.enabled = true;
            if (_it) { _it.verb = "look at phone"; _it.enabled = true; }
            StartCoroutine(Buzzing());
        }

        private IEnumerator Buzzing()
        {
            while (_step == 0)
            {
                KitchenUtil.Play(buzz, transform.position, 1f);
                StartCoroutine(Rattle(1.1f));
                if (KitchenDirector.Instance) KitchenDirector.Instance.HeartSpike(0.25f);
                for (float t = 0; t < buzzEvery && _step == 0; t += Time.deltaTime) yield return null;
            }
        }

        private IEnumerator Rattle(float duration)
        {
            for (float t = 0; t < duration && _step == 0; t += Time.deltaTime)
            {
                var j = Random.insideUnitCircle * 0.003f;
                transform.localPosition = _rest + new Vector3(j.x, 0, j.y);
                yield return null;
            }
            if (_step == 0) transform.localPosition = _rest;
        }

        public void Use()
        {
            if (_busy || _step > 0) return;
            if (!_waiting)
            {
                // picked up before it buzzed: the notification is already there waiting
                _waiting = true;
                KitchenUtil.SetScreen(screen, notification, 0.45f);
                if (KitchenDirector.Instance) KitchenDirector.Instance.PhoneTaken();
            }
            StartCoroutine(Look());
        }

        private IEnumerator Look()
        {
            _busy = true;
            _step = 1;
            if (_it) _it.enabled = false;
            var d = KitchenDirector.Instance;
            // works standing or sitting at the table; sitting, she stays in her chair
            bool seated = d && d.Seated;
            if (d)
            {
                d.HandsBusy = true;
                if (seated) { if (d.interactor) d.interactor.inputEnabled = false; }
                else d.FreezePlayer(true);
            }
            var cam = Camera.main ? Camera.main.transform : null;

            // pick it up and bring it up to her face
            Transform parent0 = transform.parent;
            Vector3 lp0 = _rest; Quaternion lr0 = transform.localRotation;
            if (cam)
            {
                transform.SetParent(cam, true);
                Vector3 p = transform.localPosition; Quaternion r = transform.localRotation;
                yield return Move(p, holdPosition, r, Quaternion.Euler(holdRotation), 0.7f);
            }
            if (glow) glow.enabled = false;   // in her hand the screen is the only light
            KitchenUtil.SetScreen(screen, cart, 0.5f);

            // just look
            yield return new WaitForSeconds(0.4f);
            if (d) d.hud.SetPrompt("Press [E] to look at the menu");
            while (!(Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)) yield return null;
            if (d) d.hud.SetPrompt("");
            _step = 2;
            KitchenUtil.SetScreen(screen, ordered, 0.5f);
            KitchenUtil.Play(buzz, transform.position, 0.5f);
            if (d) d.HeartSpike(0.5f);
            yield return new WaitForSeconds(2.6f);

            // put it back down
            if (cam)
            {
                transform.SetParent(parent0, true);
                Vector3 p = transform.localPosition; Quaternion r = transform.localRotation;
                yield return Move(p, lp0, r, lr0, 0.6f);
            }
            if (d)
            {
                if (seated) { if (d.interactor) d.interactor.inputEnabled = true; }
                else d.FreezePlayer(false);
                d.HandsBusy = false;
                d.OrderPlaced();
            }
            _busy = false;
            yield return new WaitForSeconds(10f);
            KitchenUtil.SetScreen(screen, lockScreen, 0.2f);
            if (glow) glow.enabled = false;
        }

        private IEnumerator Move(Vector3 a, Vector3 b, Quaternion ra, Quaternion rb, float dur)
        {
            for (float x = 0; x < dur; x += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, x / dur);
                transform.localPosition = Vector3.Lerp(a, b, k);
                transform.localRotation = Quaternion.Slerp(ra, rb, k);
                yield return null;
            }
            transform.localPosition = b;
            transform.localRotation = rb;
        }
    }
}
