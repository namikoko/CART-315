using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PinkBackrooms
{
    /// Objective text (top left), interact prompt (centre), thought lines (bottom), and a full-screen fader.
    /// The canvas renders through the player camera so the text gets pixelated and grained like the room.
    public class HUD : MonoBehaviour
    {
        public Text objective;
        public Text prompt;
        public Text line;
        public Text title;
        public Image fader;
        [Tooltip("The little dot in the middle. It swells when you're looking at something you can use.")]
        public Image crosshair;
        [Tooltip("No words on screen: objectives, prompts and thoughts are all switched off.")]
        public bool silent = true;
        [Tooltip("Optional dark band behind the prompt, for moments when the screen is too bright to read it.")]
        public Image promptBack;

        private bool _loud;
        private int _promptSize;

        [Tooltip("Tried in order at runtime for a typewriter / VHS feel. Falls back to the default font.")]
        public string[] fontNames = { "Courier New", "Courier", "Menlo", "Monaco", "Consolas" };
        public float typeSpeed = 0.035f;

        private Coroutine _lineRoutine;

        private void Awake()
        {
            var font = Font.CreateDynamicFontFromOSFont(fontNames, 24);
            if (font != null)
                foreach (var t in GetComponentsInChildren<Text>(true)) t.font = font;
            if (line) line.text = "";
            if (prompt) prompt.text = "";
            if (title) title.text = "";
        }

        public void SetObjective(string s)
        {
            if (silent) s = "";
            if (objective) objective.text = string.IsNullOrEmpty(s) ? "" : "Objective: " + s;
        }

        public void SetPrompt(string s)
        {
            bool usable = !string.IsNullOrEmpty(s);
            if (crosshair)
            {
                crosshair.rectTransform.sizeDelta = Vector2.one * (usable ? 7f : 3f);
                crosshair.color = usable ? new Color(1f, 0.45f, 0.7f, 1f) : new Color(1f, 0.55f, 0.75f, 0.75f);
            }
            if (prompt && prompt.text != s) prompt.text = s;   // the one line of text that stays: how to use things
            if (promptBack) promptBack.enabled = _loud && usable;
        }

        /// Bigger prompt on a dark band, readable over a blown-out picture (the binge).
        /// Bigger and outlined in hot pink: readable over a blown-out picture, still in the pink-and-white world.
        public void SetPromptLoud(bool loud)
        {
            _loud = loud;
            if (prompt)
            {
                if (_promptSize == 0) _promptSize = prompt.fontSize;
                prompt.fontSize = loud ? Mathf.RoundToInt(_promptSize * 1.5f) : _promptSize;
                prompt.color = loud ? new Color(1f, 0.97f, 0.99f) : Color.white;
                var outline = prompt.GetComponent<Outline>();
                if (outline)
                {
                    outline.effectColor = loud ? new Color(0.95f, 0.2f, 0.55f, 1f) : new Color(0.45f, 0.1f, 0.25f, 0.9f);
                    outline.effectDistance = loud ? new Vector2(2.2f, -2.2f) : new Vector2(1.5f, -1.5f);
                }
                foreach (var shadow in prompt.GetComponents<Shadow>())
                    if (!(shadow is Outline)) shadow.enabled = loud;   // the soft pink halo
            }
            if (promptBack) promptBack.enabled = loud && prompt && !string.IsNullOrEmpty(prompt.text);
        }

        private Coroutine _shout;
        /// Big, in the middle of the screen, right now (JUMP).
        public void Shout(string s, float time = 1.1f)
        {
            ShowLine(s);   // the pink line, not big red words
        }
        private IEnumerator ShoutCo(string s, float time)
        {
            int size0 = title.fontSize;
            title.text = s; title.fontSize = 64;
            var o = title.GetComponent<Outline>(); if (!o) o = title.gameObject.AddComponent<Outline>();
            o.effectColor = Color.black; o.effectDistance = new Vector2(3, -3);
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                bool on = (t * 6f) % 1f < 0.7f;
                title.color = on ? new Color(1f, 0.25f, 0.45f, 1f) : new Color(1f, 0.9f, 0.95f, 1f);
                yield return null;
            }
            title.color = new Color(1f, 0.85f, 0.9f, 0f); title.text = ""; title.fontSize = size0;
            _shout = null;
        }

        public void ShowLine(string s)
        {
            if (!line || silent) return;
            if (_lineRoutine != null) StopCoroutine(_lineRoutine);
            _lineRoutine = StartCoroutine(TypeLine(s));
        }

        private IEnumerator TypeLine(string s)
        {
            var c = line.color; c.a = 1; line.color = c;
            for (int i = 0; i <= s.Length; i++)
            {
                line.text = s.Substring(0, i);
                yield return new WaitForSeconds(typeSpeed);
            }
            yield return new WaitForSeconds(2.2f + s.Length * 0.035f);
            for (float t = 0; t < 1; t += Time.deltaTime)
            {
                c.a = 1 - t; line.color = c;
                yield return null;
            }
            line.text = "";
        }

        public IEnumerator Fade(Color from, Color to, float duration)
        {
            if (!fader) yield break;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                fader.color = Color.Lerp(from, to, t / duration);
                yield return null;
            }
            fader.color = to;
        }

        public IEnumerator ShowTitle(string s, float hold)
        {
            if (!title) yield break;
            title.text = s;
            var c = title.color;
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { c.a = t / 1.5f; title.color = c; yield return null; }
            yield return new WaitForSeconds(hold);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { c.a = 1 - t / 1.5f; title.color = c; yield return null; }
            c.a = 0; title.color = c;
        }
    }
}
