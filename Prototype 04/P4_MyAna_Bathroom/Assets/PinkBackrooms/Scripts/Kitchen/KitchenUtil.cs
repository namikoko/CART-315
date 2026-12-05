using UnityEngine;

namespace PinkBackrooms
{
    public static class KitchenUtil
    {
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// Shows a picture on a glowing screen (phone, laptop). glow 0 = switched off.
        public static void SetScreen(Renderer r, Texture tex, float glow)
        {
            if (!r) return;
            var m = r.material;
            m.SetTexture(BaseMap, tex);
            m.SetTexture(EmissionMap, tex);
            m.SetColor(BaseColor, tex ? new Color(0.25f, 0.25f, 0.25f) : new Color(0.02f, 0.02f, 0.02f));
            m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionColor, tex ? Color.white * glow : Color.black);
        }

        public static void Play(AudioClip clip, Vector3 at, float volume = 0.6f)
        {
            if (clip) AudioSource.PlayClipAtPoint(clip, at, volume);
        }
    }
}
