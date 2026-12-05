using UnityEngine;

namespace PinkBackrooms
{
    /// A body under a sheet on a morgue table. Lift the sheet.
    public class MorgueBody : MonoBehaviour
    {
        public Transform sheet;
        public Transform anchor;     // feet end of the table; the body lies along it
        public GameObject shape;     // the lump under the sheet
        [HideInInspector] public ChaseRoute route;
        [HideInInspector] public bool done;
        public void Lift() { if (route) route.Uncover(this); }
    }
}
