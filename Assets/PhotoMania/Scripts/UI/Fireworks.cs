using System.Collections.Generic;
using PhotoMania.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>UI-space fireworks and confetti.</summary>
    public class Fireworks : MonoBehaviour
    {
        class Spark { public RectTransform rt; public Image img; public Vector2 v; public float life, max, spin; public bool confetti; }
        readonly List<Spark> sparks = new List<Spark>();
        readonly Stack<Spark> pool = new Stack<Spark>();
        RectTransform rt;

        void Awake() { rt = (RectTransform)transform; }

        Spark Get()
        {
            if (pool.Count > 0) { var s = pool.Pop(); s.rt.gameObject.SetActive(true); return s; }
            var img = UIKit.Img(transform, UIKit.SolidCircle, Color.white, "Spark");
            return new Spark { rt = img.rectTransform, img = img };
        }

        public void Burst(Vector2 pos, int count = 60)
        {
            Color baseC = Color.HSVToRGB(Random.value, 0.65f, 1f);
            Color alt = Color.HSVToRGB(Random.value, 0.5f, 1f);
            for (int i = 0; i < count; i++)
            {
                var s = Get();
                float ang = Random.value * Mathf.PI * 2f;
                float spd = Random.Range(250f, 620f);
                s.v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd;
                s.max = s.life = Random.Range(0.9f, 1.6f);
                s.confetti = false;
                s.img.sprite = UIKit.SolidCircle;
                s.img.color = Random.value < 0.5f ? baseC : alt;
                float sz = Random.Range(10f, 20f);
                s.rt.sizeDelta = new Vector2(sz, sz);
                s.rt.anchorMin = s.rt.anchorMax = new Vector2(0.5f, 0.5f);
                s.rt.anchoredPosition = pos;
                sparks.Add(s);
            }
            Sfx.Boom();
        }

        public void Confetti(int count = 120)
        {
            var r = rt.rect;
            for (int i = 0; i < count; i++)
            {
                var s = Get();
                s.confetti = true;
                s.img.sprite = UIKit.Flat;
                s.img.color = Color.HSVToRGB(Random.value, 0.55f, 1f);
                s.rt.sizeDelta = new Vector2(Random.Range(12f, 22f), Random.Range(20f, 34f));
                s.rt.anchorMin = s.rt.anchorMax = new Vector2(0.5f, 0.5f);
                s.rt.anchoredPosition = new Vector2(Random.Range(-r.width / 2, r.width / 2), r.height / 2 + Random.Range(20f, 400f));
                s.v = new Vector2(Random.Range(-80f, 80f), Random.Range(-260f, -120f));
                s.spin = Random.Range(-360f, 360f);
                s.max = s.life = Random.Range(3f, 5f);
                sparks.Add(s);
            }
        }

        public void Show(float duration = 2.5f)
        {
            Tween.Run(ShowRoutine(duration));
        }

        System.Collections.IEnumerator ShowRoutine(float duration)
        {
            Confetti(140);
            var r = rt.rect;
            float t = 0;
            while (t < duration)
            {
                Burst(new Vector2(Random.Range(-r.width * 0.38f, r.width * 0.38f), Random.Range(-r.height * 0.1f, r.height * 0.35f)), Random.Range(45, 75));
                float wait = Random.Range(0.18f, 0.38f);
                t += wait;
                yield return new WaitForSecondsRealtime(wait);
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.life -= dt;
                if (s.life <= 0f)
                {
                    s.rt.gameObject.SetActive(false);
                    pool.Push(s);
                    sparks.RemoveAt(i);
                    continue;
                }
                if (s.confetti)
                {
                    s.v.x += Mathf.Sin(Time.unscaledTime * 3f + i) * 60f * dt;
                    s.rt.localRotation = Quaternion.Euler(0, 0, s.rt.localEulerAngles.z + s.spin * dt);
                }
                else
                {
                    s.v *= Mathf.Pow(0.12f, dt);
                    s.v.y -= 260f * dt;
                }
                s.rt.anchoredPosition += s.v * dt;
                var c = s.img.color; c.a = Mathf.Clamp01(s.life / (s.max * 0.4f)); s.img.color = c;
            }
        }
    }
}
