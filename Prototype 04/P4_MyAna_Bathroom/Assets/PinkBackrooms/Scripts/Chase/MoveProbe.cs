using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PinkBackrooms
{
    /// Debug only: starts the chase and checks whether the player can actually move. Writes Tools~/playtest/move_probe.txt.
    public class MoveProbe : MonoBehaviour
    {
        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            ChaseState.Active = true; ChaseState.Caught = 0;
            SceneManager.LoadScene("Kitchen");
            yield return new WaitForSeconds(1.5f);
            var sb = new StringBuilder();
            var d = KitchenDirector.Instance;
            var p = d ? d.player : null;
            if (!p) { sb.AppendLine("no player"); Write(sb); yield break; }
            var cc = p.GetComponent<CharacterController>();
            sb.AppendLine($"pos {p.position:F3} ccEnabled {cc && cc.enabled} grounded {(cc ? cc.isGrounded : false)} h {(cc ? cc.height : 0)} c {(cc ? cc.center : Vector3.zero)} r {(cc ? cc.radius : 0)} skin {(cc ? cc.skinWidth : 0)}");
            foreach (var mb in p.GetComponents<MonoBehaviour>())
            {
                sb.Append($"  {mb.GetType().Name} enabled={mb.enabled}");
                foreach (var f in mb.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                    if (f.FieldType == typeof(float) || f.FieldType == typeof(bool)) sb.Append($" {f.Name}={f.GetValue(mb)}");
                sb.AppendLine();
            }
            if (cc)
            {
                Vector3 a = p.position + cc.center + Vector3.up * (cc.height / 2 - cc.radius);
                Vector3 b = p.position + cc.center - Vector3.up * (cc.height / 2 - cc.radius);
                foreach (var c in Physics.OverlapCapsule(a, b, cc.radius + cc.skinWidth))
                    if (c.transform != p) sb.AppendLine($"  overlaps {c.name} ({c.GetType().Name}) trigger={c.isTrigger}");
                Vector3 before = p.position;
                var fl = cc.Move(p.forward * 0.4f);
                sb.AppendLine($"move fwd: {before:F3} -> {p.position:F3} flags {fl}");
                before = p.position;
                fl = cc.Move(-p.forward * 0.4f);
                sb.AppendLine($"move back: {before:F3} -> {p.position:F3} flags {fl}");
            }
            Write(sb);
            Destroy(gameObject);
        }
        void Write(StringBuilder sb) => File.WriteAllText(Path.Combine(Application.dataPath, "../Tools~/playtest/move_probe.txt"), sb.ToString());
    }
}
