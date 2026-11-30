using UnityEngine;

namespace PinkBackrooms
{
    /// Her body. The player camera never sees it (it's on its own layer); only the reflections and the webcam do.
    /// Follows the player around, sits when she sits, and brings a hand to her mouth when she bites.
    /// Each reflective surface can render it at a different width, so no two of them agree.
    public class ReflectionBody : MonoBehaviour
    {
        [Tooltip("Scaled for width. Everything visible lives under this.")]
        public Transform shape;
        public Transform head;
        public Transform legs;
        public Transform eatingArm;
        [Tooltip("Eye height above the feet. Sitting just drops the whole body and folds the legs forward at the hips.")]
        public float eyeHeight = 1.6f;
        public bool sitting;

        private Transform _cam;
        private float _bite;           // 1 right after a bite, eases back to 0
        private float _width = 1f;
        private bool _eatForever;
        private Vector3 _shapeScale;

        private void Awake() { if (shape) _shapeScale = shape.localScale; }

        public void Bite() { _bite = 1f; }

        private void LateUpdate()
        {
            if (!_cam && Camera.main) _cam = Camera.main.transform;
            if (!_cam) return;
            Vector3 eye = _cam.position;
            float yaw = _cam.eulerAngles.y;
            transform.position = eye - Vector3.up * eyeHeight;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (head) head.localRotation = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0, _cam.eulerAngles.x), -40, 50), 0, 0);
            if (legs) legs.localRotation = Quaternion.Euler(sitting ? -85f : 0f, 0, 0);
            _bite = Mathf.MoveTowards(_bite, 0, Time.deltaTime * 1.4f);
            Pose();
        }

        private void Pose()
        {
            if (shape) shape.localScale = new Vector3(_shapeScale.x * _width, _shapeScale.y, _shapeScale.z * Mathf.Lerp(1f, _width, 0.8f));
            float lift = _eatForever ? Mathf.Abs(Mathf.Sin(Time.time * 2.1f)) : Mathf.Sin(Mathf.Clamp01(_bite) * Mathf.PI);
            if (eatingArm) eatingArm.localRotation = Quaternion.Euler(-lift * 135f, 0, lift * 12f);
        }

        /// Set right before one reflection camera renders; Restore puts it back for the next one.
        public void Override(float width, bool eatForever)
        {
            _width = width;
            _eatForever = eatForever;
            Pose();
        }

        public void Restore()
        {
            _width = 1f;
            _eatForever = false;
            Pose();
        }
    }
}
