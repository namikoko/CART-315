using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PinkBackrooms
{
    /// A low-res reflection on a dark surface (the mirror, the microwave door, the oven door, the window).
    /// A small camera sits at the player's eye mirrored through the glass and renders into a tiny texture,
    /// so it's a real reflection of the room and of her body. Each surface draws her at its own width.
    public class FakeReflection : MonoBehaviour
    {
        [Tooltip("The glass. A Quad whose front faces into the room.")]
        public Renderer glass;
        [Tooltip("Glass size in metres (width, height).")]
        public Vector2 size = new Vector2(0.5f, 0.3f);
        public Vector2Int resolution = new Vector2Int(96, 64);
        [Header("Her, in this one")]
        public ReflectionBody body;
        [Tooltip("1 = how she is. Below is thinner, above is wider.")]
        public float width = 1f;
        [Tooltip("Width keeps changing by this much, so this one never settles.")]
        public float wobble = 0f;
        public float wobbleSpeed = 0.4f;
        [Tooltip("Her reflection here keeps eating, whatever she's doing.")]
        public bool keepsEating;
        [Header("Look")]
        [Tooltip("How bright the reflection is.")]
        public float brightness = 0.55f;
        public float maxDistance = 6f;

        private Camera _cam;
        private RenderTexture _rt;
        private Camera _main;

        public float CurrentWidth => width + wobble * Mathf.Sin(Time.time * wobbleSpeed + GetInstanceID() * 0.37f);

        private void Start()
        {
            _rt = new RenderTexture(resolution.x, resolution.y, 16) { filterMode = FilterMode.Point, name = name + " Reflection" };
            var go = new GameObject(name + " Reflection Camera");
            go.transform.SetParent(transform, false);
            _cam = go.AddComponent<Camera>();
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.depth = -50;
            _cam.cullingMask = ~0;
            _cam.enabled = false;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;

            if (glass)
            {
                var m = glass.material;
                m.SetTexture("_BaseMap", _rt);
                m.SetTexture("_EmissionMap", _rt);
                // a mirror flips left and right
                m.SetTextureScale("_BaseMap", new Vector2(-1, 1));
                m.SetTextureOffset("_BaseMap", new Vector2(1, 0));
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white * brightness);
                m.SetColor("_BaseColor", new Color(0.15f, 0.15f, 0.15f));
            }
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBegin;
            RenderPipelineManager.endCameraRendering += OnEnd;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            RenderPipelineManager.endCameraRendering -= OnEnd;
            if (_cam) _cam.enabled = false;
        }

        private void OnDestroy() { if (_rt) _rt.Release(); }

        private void OnBegin(ScriptableRenderContext ctx, Camera c)
        {
            if (c == _cam && body) body.Override(CurrentWidth, keepsEating);
        }

        private void OnEnd(ScriptableRenderContext ctx, Camera c)
        {
            if (c == _cam && body) body.Restore();
        }

        private void LateUpdate()
        {
            if (!_cam || !glass) return;
            if (!_main) _main = Camera.main;
            if (!_main) return;

            Vector3 c = glass.transform.position;
            Vector3 n = -glass.transform.forward;              // a Quad's visible side faces its -Z
            Vector3 eye = _main.transform.position;
            float d = Vector3.Dot(eye - c, n);
            Vector3 toGlass = c - eye;
            bool show = d > 0.05f && toGlass.magnitude < maxDistance && Vector3.Dot(_main.transform.forward, toGlass.normalized) > 0.1f;
            _cam.enabled = show;
            if (!show) return;

            // stand behind the glass where her eye would be in the mirror world, and look back out through it
            Vector3 p = eye - 2f * d * n;
            _cam.transform.position = p;
            _cam.transform.rotation = Quaternion.LookRotation(c - p, Vector3.up);
            float dist = (c - p).magnitude;
            _cam.fieldOfView = 2f * Mathf.Atan(size.y * 0.5f / dist) * Mathf.Rad2Deg;
            _cam.aspect = size.x / size.y;
            _cam.ResetProjectionMatrix();

            // clip exactly at the glass so the wall and the appliance behind it don't get in the way
            var w2c = _cam.worldToCameraMatrix;
            Vector3 cp = w2c.MultiplyPoint(c);
            Vector3 cn = w2c.MultiplyVector(n).normalized;
            _cam.projectionMatrix = _cam.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
        }
    }
}
