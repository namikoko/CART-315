using UnityEngine;

namespace PinkBackrooms
{
    /// The notes on the fridge door. They only change while you're not looking at them.
    /// Stage 0: a few neat ones. Stage 1 (after the order): messier, more. Stage 2 (after): the whole door.
    public class StickyNotes : MonoBehaviour
    {
        public Renderer[] notes = new Renderer[0];
        public Texture[] stage0 = new Texture[0];
        public Texture[] stage1 = new Texture[0];
        public Texture[] stage2 = new Texture[0];
        [Tooltip("Right before the way out: the whole door, no more pretending to be kind.")]
        public Texture[] stage3 = new Texture[0];
        [Tooltip("How many notes are up in each stage.")]
        public int[] countPerStage = { 5, 9, 24, 24 };

        private int _stage;
        private Texture[] _shown;
        private Camera _cam;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        private void Start()
        {
            _shown = new Texture[notes.Length];
            for (int i = 0; i < notes.Length; i++) Apply(i);
        }

        public void SetStage(int stage) { _stage = Mathf.Clamp(stage, 0, 3); }

        /// Changes every note at once, in plain view.
        public void ForceStage(int stage)
        {
            SetStage(stage);
            if (_shown == null) return;
            for (int i = 0; i < notes.Length; i++) Apply(i);
        }

        private Texture Want(int i, out bool visible)
        {
            int count = countPerStage[Mathf.Min(_stage, countPerStage.Length - 1)];
            visible = i < count;
            var set = _stage == 0 ? stage0 : _stage == 1 ? stage1 : _stage == 2 ? stage2 : stage3;
            if (set.Length == 0) return null;
            // mix in the older notes so the door looks layered, not swapped out (not at the end: all of them shout)
            if (_stage > 0 && _stage < 3 && i % 3 == 2 && stage0.Length > 0) return stage0[i % stage0.Length];
            return set[i % set.Length];
        }

        private void Apply(int i)
        {
            var tex = Want(i, out bool visible);
            var r = notes[i];
            if (!r) return;
            r.gameObject.SetActive(visible);
            if (tex && tex != _shown[i])
            {
                var m = r.material;
                m.SetTexture(BaseMap, tex);
                // in the dark after the binge they still read: they glow a little
                if (_stage >= 2)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetTexture("_EmissionMap", tex);
                    m.SetColor("_EmissionColor", Color.white * (_stage == 3 ? 0.6f : 0.3f));
                }
                _shown[i] = tex;
            }
        }

        private bool InView(Transform t)
        {
            if (!_cam) _cam = Camera.main;
            if (!_cam) return false;
            var to = t.position - _cam.transform.position;
            return to.magnitude < 8f && Vector3.Dot(_cam.transform.forward, to.normalized) > 0.45f;
        }

        private void Update()
        {
            if (_shown == null) return;
            for (int i = 0; i < notes.Length; i++)
            {
                if (!notes[i]) continue;
                var tex = Want(i, out bool visible);
                bool differs = notes[i].gameObject.activeSelf != visible || (visible && tex != _shown[i]);
                if (differs && !InView(notes[i].transform)) Apply(i);
            }
        }
    }
}
