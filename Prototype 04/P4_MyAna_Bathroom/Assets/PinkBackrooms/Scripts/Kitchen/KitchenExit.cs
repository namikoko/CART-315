using UnityEngine;

namespace PinkBackrooms
{
    /// The far end of the fridge. Walk far enough in and the level ends.
    public class KitchenExit : MonoBehaviour
    {
        public float radius = 1.2f;
        public bool armed;

        private void Update()
        {
            var d = KitchenDirector.Instance;
            if (!armed || d == null || d.player == null) return;
            var p = d.player.position; p.y = transform.position.y;
            if (Vector3.Distance(p, transform.position) < radius)
            {
                armed = false;
                d.Exit();
            }
        }
    }
}
