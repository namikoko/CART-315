using System.Collections;
using UnityEngine;

namespace PinkBackrooms
{
    /// Making tea is slow on purpose: fill time, wait for the boil, wait for the whistle, pour.
    public class KitchenKettle : MonoBehaviour
    {
        public AudioSource boil;
        public AudioClip whistle;
        public AudioClip pour;
        public ParticleSystem steam;
        [Tooltip("Shown on the table once the tea is poured.")]
        public GameObject mugOfTea;
        public float boilTime = 6.5f;

        private Interactable _it;
        private bool _busy;

        private void Awake() { _it = GetComponent<Interactable>(); }

        public void Use()
        {
            if (_busy || !isActiveAndEnabled) return;
            StartCoroutine(Brew());
        }

        private IEnumerator Brew()
        {
            _busy = true;
            if (_it) _it.enabled = false;
            if (boil) boil.Play();
            if (steam) steam.Play();
            yield return new WaitForSeconds(boilTime);
            KitchenUtil.Play(whistle, transform.position, 0.5f);
            yield return new WaitForSeconds(2f);
            if (boil) boil.Stop();
            KitchenUtil.Play(pour, transform.position, 0.5f);
            yield return new WaitForSeconds(1.2f);
            if (steam) steam.Stop();
            if (mugOfTea) mugOfTea.SetActive(true);
            if (KitchenDirector.Instance) KitchenDirector.Instance.Ritual("tea");
            _busy = false;
            var d = KitchenDirector.Instance;
            if (_it && (d == null || d.Current < KitchenDirector.Phase.Binge)) _it.enabled = true;
        }

        private void OnDisable()
        {
            if (boil) boil.Stop();
            if (steam) steam.Stop();
        }
    }
}
