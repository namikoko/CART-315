using UnityEngine;

namespace PinkBackrooms
{
    /// Ana. She lives on the reflection-only layer, so the player never sees her directly:
    /// only in the mirror, standing right behind her, over her shoulder. Turn around and nobody is there.
    /// Her head jerks a few degrees at a time, like she's moving a few frames at a time.
    public class AnaFigure : MonoBehaviour
    {
        [Tooltip("How far behind the player she stands.")]
        public float behind = 0.75f;
        [Tooltip("Sideways offset so she shows over the shoulder.")]
        public float side = 0.32f;
        [Tooltip("She creeps closer while you look.")]
        public float creepPerSecond = 0.04f;
        public float minBehind = 0.35f;
        public Transform head;
        [Tooltip("The end: she stops standing behind you. She stands where you are. The reflection is her.")]
        public bool isYou;
        [Header("Feeding tube")]
        public LineRenderer tube;
        [Tooltip("Where the tube goes in (nose), where it's taped (cheek), and where it leaves the collar.")]
        public Transform nose, cheek, collar;
        [Tooltip("How far it trails along the floor behind her.")]
        public float trail = 1.6f;

        private Transform _cam;
        private float _nextTwitch;
        private Quaternion _headBase;
        private float _behindNow;

        private void OnEnable()
        {
            _behindNow = behind;
            if (head) _headBase = head.localRotation;
        }

        /// She jumps closer, a few frames at a time.
        public void Lunge(float metres) { _behindNow = Mathf.Max(minBehind, _behindNow - metres); }

        private void LateUpdate()
        {
            if (!_cam && Camera.main) _cam = Camera.main.transform;
            if (!_cam) return;
            _behindNow = Mathf.Max(minBehind, _behindNow - creepPerSecond * Time.deltaTime);

            Vector3 fwd = _cam.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 0.001f) fwd = _cam.up; fwd.y = 0; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 feet = _cam.position; feet.y = 0f;
            transform.position = isYou ? feet : feet - fwd * _behindNow + right * side;
            transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);

            if (tube && nose && cheek && collar)
            {
                Vector3 back = -transform.forward;
                Vector3 floor0 = transform.position + back * 0.25f + Vector3.up * 0.01f;
                tube.positionCount = 7;
                tube.SetPosition(0, nose.position);
                tube.SetPosition(1, cheek.position);
                tube.SetPosition(2, Vector3.Lerp(cheek.position, collar.position, 0.5f) + transform.right * 0.02f);
                tube.SetPosition(3, collar.position);
                tube.SetPosition(4, Vector3.Lerp(collar.position, floor0, 0.6f) + back * 0.12f);
                tube.SetPosition(5, floor0);
                tube.SetPosition(6, floor0 + back * trail + transform.right * 0.2f);
            }

            if (head && Time.time > _nextTwitch)
            {
                _nextTwitch = Time.time + Random.Range(0.08f, 0.9f);
                head.localRotation = _headBase * Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(-5f, 5f), Random.Range(-6f, 6f));
            }
        }
    }
}
