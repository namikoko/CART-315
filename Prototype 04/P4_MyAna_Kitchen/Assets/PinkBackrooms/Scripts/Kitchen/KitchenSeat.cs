using UnityEngine;

namespace PinkBackrooms
{
    /// The chair at the table. The director decides what sitting down means right now.
    public class KitchenSeat : MonoBehaviour
    {
        [Tooltip("Where her eyes are while she sits (world).")]
        public Vector3 eye;
        public float yaw;
        public float pitch = -22f;
        [Tooltip("Where she stands when she gets up (feet, world).")]
        public Vector3 standPosition;

        public void Use()
        {
            if (KitchenDirector.Instance) KitchenDirector.Instance.Sit(this);
        }
    }
}
