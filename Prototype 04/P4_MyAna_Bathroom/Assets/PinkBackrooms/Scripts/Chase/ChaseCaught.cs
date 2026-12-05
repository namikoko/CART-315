using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// She got you. Jump scare: her real face right in front of yours, the scream, then her own hands come up over your eyes.
    /// Black. A whisper. "but you're so pretty..." Back to the start of the fridge tunnel.
    public static class ChaseCaught
    {
        public static IEnumerator Run(HUD hud, AudioClip[] whispers, AudioClip grab, AudioClip scream, AudioClip sting, Transform ana, Camera cam)
        {
            var src = new GameObject("Caught Sound").AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            Vector3 at = cam ? cam.transform.position : Vector3.zero;

            foreach (var fx in Object.FindObjectsByType<ChaseFX>(FindObjectsSortMode.None)) fx.enabled = false;
            // 0. she grabs you from behind: yanked back, the whole view shaking
            if (grab) src.PlayOneShot(grab, 1f);
            if (cam)
            {
                Vector3 c0 = cam.transform.localPosition; Quaternion q0 = cam.transform.localRotation;
                for (float t = 0; t < 0.4f; t += Time.deltaTime)
                {
                    float k = 1f - t / 0.4f;
                    cam.transform.localPosition = c0 + new Vector3(0, -0.04f, -0.12f) * Mathf.Sin(Mathf.Min(1f, t / 0.08f) * Mathf.PI * 0.5f) + Random.insideUnitSphere * 0.035f * k;
                    cam.transform.localRotation = q0 * Quaternion.Euler(Random.Range(-8f, 8f) * k - 10f * k, Random.Range(-8f, 8f) * k, Random.Range(-14f, 14f) * k);
                    if (hud && hud.fader) hud.fader.color = new Color(0f, 0f, 0f, Random.value < 0.4f ? 0.6f : 0.1f);
                    yield return null;
                }
                cam.transform.localPosition = c0; cam.transform.localRotation = q0;
                at = cam.transform.position;
            }

            // 1. her face, a hand's width from yours
            Light faceLight = null;
            Transform face = null, lArm = null, lFore = null, lHand = null, lTip = null, rArm = null, rFore = null, rHand = null, rTip = null;
            if (ana && cam)
            {
                var ch = ana.GetComponent<AnaChaser>(); if (ch) ch.enabled = false;
                foreach (var t in ana.GetComponentsInChildren<Transform>(true))
                {
                    switch (t.name)
                    {
                        case "headfront": face = t; break;
                        case "mixamorig:LeftArm": lArm = t; break;
                        case "mixamorig:LeftForeArm": lFore = t; break;
                        case "mixamorig:LeftHand": lHand = t; break;
                        case "mixamorig:LeftHandMiddle4": lTip = t; break;
                        case "mixamorig:RightArm": rArm = t; break;
                        case "mixamorig:RightForeArm": rFore = t; break;
                        case "mixamorig:RightHand": rHand = t; break;
                        case "mixamorig:RightHandMiddle4": rTip = t; break;
                    }
                }
                Vector3 fwd = cam.transform.forward; fwd.y = 0; fwd.Normalize();
                ana.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
                Vector3 target = at + fwd * 0.27f - Vector3.up * 0.03f;
                if (!face)
                    foreach (var t in ana.GetComponentsInChildren<Transform>(true))
                        if (t.name.EndsWith("Head") && !t.name.Contains("Top")) { face = t; break; }   // the girls from the ward have no face marker: use the head
                if (face) ana.position += target - face.position;
                // the IV pole she drags would cut right across your eyes: not in this shot
                foreach (var rd in ana.GetComponentsInChildren<Renderer>(true)) if (rd.name.StartsWith("Ana IV")) rd.enabled = false;
                // light on her face, from you
                var lg = new GameObject("Her Face Light").AddComponent<Light>();
                lg.type = LightType.Point; lg.color = new Color(1f, 0.86f, 0.9f); lg.intensity = 0.7f; lg.range = 0.75f; lg.shadows = LightShadows.None;
                lg.transform.position = at + fwd * 0.04f + Vector3.up * 0.05f;
                faceLight = lg;
            }
            if (scream) src.PlayOneShot(scream, 1f);
            if (sting) src.PlayOneShot(sting, 1f);

            // 2. shake, red flashes
            Vector3 camLocal = cam ? cam.transform.localPosition : Vector3.zero;
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.6f;
                if (cam) cam.transform.localPosition = camLocal + Random.insideUnitSphere * 0.02f * k;
                if (hud && hud.fader) hud.fader.color = new Color(0.7f, 0f, 0f, Random.value < 0.3f ? 0.5f : 0.12f);
                yield return null;
            }
            if (hud && hud.fader) hud.fader.color = new Color(0, 0, 0, 0);

            // 3. her hands come up over your eyes
            if (cam)
            {
                Vector3 right = cam.transform.right, up = cam.transform.up, f = cam.transform.forward;
                Vector3 lGoal = at + f * 0.07f + right * 0.035f - up * 0.01f;    // her left hand lands on your right eye
                Vector3 rGoal = at + f * 0.07f - right * 0.035f - up * 0.01f;
                Vector3 l0 = lTip ? lTip.position : lGoal, r0 = rTip ? rTip.position : rGoal;
                for (float t = 0; t < 0.3f; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0, 1, t / 0.3f);
                    if (cam) cam.transform.localPosition = camLocal + Random.insideUnitSphere * 0.006f;
                    Reach(lArm, lFore, lHand, lTip, Vector3.Lerp(l0, lGoal, k));
                    Reach(rArm, rFore, rHand, rTip, Vector3.Lerp(r0, rGoal, k));
                    yield return null;
                }
                Reach(lArm, lFore, lHand, lTip, lGoal);
                Reach(rArm, rFore, rHand, rTip, rGoal);
                yield return new WaitForSeconds(0.35f);
                cam.transform.localPosition = camLocal;
            }

            // 4. black. she whispers.
            if (hud && hud.fader) hud.fader.color = Color.black;
            if (ana) ana.gameObject.SetActive(false);
            if (faceLight) Object.Destroy(faceLight.gameObject);
            var music = GameObject.Find("Chase Music");
            var m = music ? music.GetComponent<AudioSource>() : null;
            if (m) m.volume *= 0.25f;
            if (whispers != null && whispers.Length > 0)
            {
                var w = whispers[Random.Range(0, whispers.Length)];
                if (w) src.PlayOneShot(w, 1f);
            }
            if (hud) hud.ShowLine("but you're so pretty...");
            yield return new WaitForSeconds(2.8f);
            ChaseState.Caught++;
            // back to the start of the fridge tunnel
            if (Application.CanStreamedLevelBeLoaded("Kitchen")) SceneManager.LoadScene(ChaseState.RestartScene);
        }

        /// Bend her arm so the tip of her hand ends up at goal (a few passes of simple joint-by-joint aiming).
        static void Reach(Transform arm, Transform fore, Transform hand, Transform tip, Vector3 goal)
        {
            if (!arm || !fore || !hand || !tip) return;
            var chain = new[] { hand, fore, arm };
            for (int it = 0; it < 8; it++)
                foreach (var j in chain)
                {
                    Vector3 a = tip.position - j.position, b = goal - j.position;
                    if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) continue;
                    j.rotation = Quaternion.FromToRotation(a, b) * j.rotation;
                }
        }
    }
}
