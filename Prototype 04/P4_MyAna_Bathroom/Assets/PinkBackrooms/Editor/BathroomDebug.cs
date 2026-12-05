using UnityEditor;
using UnityEngine;

namespace PinkBackrooms.EditorTools
{
    public static class BathroomDebug
    {
        [MenuItem("My Ana/Debug/Start Chase in Kitchen (Play mode)")]
        static void StartChase()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play first."); return; }
            PinkBackrooms.ChaseState.Active = true;
            PinkBackrooms.ChaseState.Caught = 0;
            UnityEngine.SceneManagement.SceneManager.LoadScene("Kitchen");
        }

        [MenuItem("My Ana/Debug/Caught Screenshot (Play mode)")]
        static void CaughtShot()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play first."); return; }
            new GameObject("Caught Shot").AddComponent<PinkBackrooms.CaughtShot>();
        }

        [MenuItem("My Ana/Debug/Ward Screenshot (Play mode, Hallway)")]
        static void WardShot()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play in the Hallway first."); return; }
            new GameObject("Ward Shot").AddComponent<PinkBackrooms.WardShot>();
        }

        [MenuItem("My Ana/Debug/Ending Screenshots (Play mode)")]
        static void EndShot()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play first."); return; }
            new GameObject("End Shot").AddComponent<PinkBackrooms.EndShot>();
        }

        [MenuItem("My Ana/Debug/Move Probe (Play mode)")]
        static void MoveProbe()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play first."); return; }
            new GameObject("Move Probe").AddComponent<PinkBackrooms.MoveProbe>();
        }

        [MenuItem("My Ana/Debug/Route Screenshots (Play mode, Hallway)")]
        static void RouteShot()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play in the Hallway first."); return; }
            new GameObject("Route Shot").AddComponent<PinkBackrooms.RouteShot>();
        }

        [MenuItem("My Ana/Debug/Bathroom Door Look (Play mode)")]
        static void DoorLook()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play first."); return; }
            new GameObject("Door Look").AddComponent<PinkBackrooms.DoorLook>();
        }

        [MenuItem("My Ana/Debug/Door Probe (Play mode)")]
        static void DoorProbe()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play first."); return; }
            new GameObject("Door Probe").AddComponent<PinkBackrooms.DoorProbe>();
        }

        [MenuItem("My Ana/Debug/Bathroom Autoplay (Play mode)")]
        static void Autoplay()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play in the Bathroom scene first."); return; }
            new GameObject("Bathroom Autoplay").AddComponent<BathroomAutoplay>();
        }

        [MenuItem("My Ana/Debug/Bathroom Autoplay - Ending Only (Play mode)")]
        static void AutoplayEnd()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play in the Bathroom scene first."); return; }
            new GameObject("Bathroom Autoplay").AddComponent<BathroomAutoplay>().skipToEnd = true;
        }
    
        [MenuItem("My Ana/Debug/Mirror Screenshot (Play mode)")]
        static void Mirror()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play in the Bathroom scene first."); return; }
            new GameObject("Mirror Shot").AddComponent<MirrorShot>();
        }

        [MenuItem("My Ana/Debug/Effects Screenshot (Play mode)")]
        static void FxShot()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play in the Bathroom scene first."); return; }
            new GameObject("Fx Shot").AddComponent<FxShot>();
        }

        [MenuItem("My Ana/Debug/Jump Scare Screenshot (Play mode)")]
        static void ScareShot()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Press Play in the Bathroom scene first."); return; }
            new GameObject("Scare Shot").AddComponent<ScareShot>();
        }
    }
}
