using UnityEngine;

namespace PinkBackrooms
{
    /// Carried between scenes while Ana is after you. Set when you run out of the bathroom,
    /// read by the kitchen and the hallway, cleared when your bedroom door shuts behind you.
    public static class ChaseState
    {
        public static bool Active;
        /// Where you start again when she catches you (the fridge tunnel; the pink door when testing from there).
        public static string RestartScene = "Kitchen";
        /// How many times she has caught you this run. Every time, it gets worse.
        public static int Caught;
        /// Made it to the bedroom: the bedroom plays the mirror ending.
        public static bool Arrived;
        /// The ending is over: wake on the bathroom floor with the shower running, then the bedroom again.
        public static bool EndFloor;
        /// The very end: dead on a morgue table. Then your bed again.
        public static bool EndMorgue;

        /// The chase music lives on its own object so it carries across scenes.
        public static AudioSource Music(AudioClip clip)
        {
            var go = GameObject.Find("Chase Music");
            AudioSource src = go ? go.GetComponent<AudioSource>() : null;
            if (!src && clip)
            {
                go = new GameObject("Chase Music");
                Object.DontDestroyOnLoad(go);
                src = go.AddComponent<AudioSource>();
                src.clip = clip; src.loop = true; src.spatialBlend = 0f; src.Play();
            }
            if (src) src.volume = Mathf.Min(1f, 0.75f + Caught * 0.1f);   // louder every time she gets you
            return src;
        }

        /// Take the mouse back, so the keys work straight away (freezing the player lets go of it).
        /// Call every frame while you should be able to move: takes the mouse as soon as the game window has focus.
        public static void KeepCursor()
        {
            if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }
        public static void GrabCursor()
        {
            if (!Application.isFocused) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public static void StopMusic()
        {
            var go = GameObject.Find("Chase Music");
            if (go) Object.Destroy(go);
        }
        /// GetComponent, or add it if it isn't there. (Unity's "missing" isn't real null, so ?? doesn't work.)
        public static T Ensure<T>(GameObject go) where T : Component { var c = go.GetComponent<T>(); return c ? c : go.AddComponent<T>(); }
    }
}
