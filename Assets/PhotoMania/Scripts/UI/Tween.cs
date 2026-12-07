using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PhotoMania.UI
{
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InCubic(float t) => t * t * t;
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        public static float OutBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f); }
        public static float InBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1f; return c3 * t * t * t - c1 * t * t; }
        public static float OutElastic(float t)
        {
            if (t <= 0f) return 0f; if (t >= 1f) return 1f;
            const float c4 = (2f * Mathf.PI) / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }
        public static float OutExpo(float t) => t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
    }

    /// <summary>Tiny coroutine tween runner. Tweens are keyed by owner so a new tween replaces the old one.</summary>
    public class Tween : MonoBehaviour
    {
        static Tween inst;
        readonly Dictionary<(UnityEngine.Object, string), Coroutine> running = new Dictionary<(UnityEngine.Object, string), Coroutine>();

        static Tween I
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("Tween");
                    DontDestroyOnLoad(go);
                    inst = go.AddComponent<Tween>();
                }
                return inst;
            }
        }

        public static Coroutine Run(IEnumerator routine) => I.StartCoroutine(routine);
        public static void Stop(Coroutine c) { if (c != null && inst != null) inst.StopCoroutine(c); }

        /// <summary>Animates t from 0..1 over duration. unscaled = ignores pause (Time.timeScale).</summary>
        public static Coroutine To(UnityEngine.Object owner, string key, float duration, Func<float, float> ease, Action<float> step, Action done = null, bool unscaled = false, float delay = 0f)
        {
            var k = (owner, key);
            if (owner != null && I.running.TryGetValue(k, out var old) && old != null) I.StopCoroutine(old);
            var c = I.StartCoroutine(I.Routine(owner, k, duration, ease ?? Ease.Linear, step, done, unscaled, delay));
            if (owner != null) I.running[k] = c;
            return c;
        }

        public static void Kill(UnityEngine.Object owner, string key)
        {
            if (inst == null) return;
            var k = (owner, key);
            if (inst.running.TryGetValue(k, out var c) && c != null) inst.StopCoroutine(c);
            inst.running.Remove(k);
        }

        IEnumerator Routine(UnityEngine.Object owner, (UnityEngine.Object, string) key, float duration, Func<float, float> ease, Action<float> step, Action done, bool unscaled, float delay)
        {
            while (delay > 0f)
            {
                delay -= unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                yield return null;
            }
            float t = 0f;
            while (t < duration)
            {
                if (owner == null && !ReferenceEquals(owner, null)) yield break; // destroyed owner
                try { step(ease(Mathf.Clamp01(t / duration))); }
                catch (MissingReferenceException) { yield break; }
                yield return null;
                t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            }
            if (owner == null && !ReferenceEquals(owner, null)) yield break;
            try { step(ease(1f)); } catch (MissingReferenceException) { yield break; }
            running.Remove(key);
            done?.Invoke();
        }

        // convenience
        public static Coroutine Move(RectTransform rt, Vector2 to, float dur, Func<float, float> ease = null, Action done = null, bool unscaled = false, float delay = 0f)
        {
            Vector2 from = rt.anchoredPosition;
            return To(rt, "move", dur, ease ?? Ease.OutCubic, t => rt.anchoredPosition = Vector2.LerpUnclamped(from, to, t), done, unscaled, delay);
        }

        public static Coroutine Size(RectTransform rt, Vector2 to, float dur, Func<float, float> ease = null, Action done = null, bool unscaled = false)
        {
            Vector2 from = rt.sizeDelta;
            return To(rt, "size", dur, ease ?? Ease.OutCubic, t => rt.sizeDelta = Vector2.LerpUnclamped(from, to, t), done, unscaled);
        }

        public static Coroutine Scale(Transform tr, float to, float dur, Func<float, float> ease = null, Action done = null, bool unscaled = false, float delay = 0f)
        {
            float from = tr.localScale.x;
            return To(tr, "scale", dur, ease ?? Ease.OutBack, t => { float s = Mathf.LerpUnclamped(from, to, t); tr.localScale = new Vector3(s, s, 1); }, done, unscaled, delay);
        }

        public static Coroutine Fade(CanvasGroup g, float to, float dur, Action done = null, bool unscaled = false, float delay = 0f)
        {
            float from = g.alpha;
            return To(g, "fade", dur, Ease.Linear, t => g.alpha = Mathf.Lerp(from, to, t), done, unscaled, delay);
        }
    }
}
