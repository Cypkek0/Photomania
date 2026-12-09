using System.Collections.Generic;
using PhotoMania.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>
    /// Ben-Day dotted background: a solid base color plus a tiling dot mask (DotMask.png, made from background.jpg),
    /// so the palette can glide to new colors (picked at random per round). The drift toward the top right is the
    /// Dots_Drift clip on this object's Animator; faster moods just speed the Animator up.
    /// </summary>
    public class DotBackground : MonoBehaviour
    {
        static readonly (Color baseC, Color dot)[] calm =
        {
            (new Color32(240, 150, 150, 255), new Color32(250, 240, 235, 255)),
            (new Color32(150, 200, 240, 255), new Color32(245, 250, 255, 255)),
            (new Color32(180, 225, 170, 255), new Color32(250, 255, 240, 255)),
            (new Color32(210, 175, 240, 255), new Color32(255, 245, 255, 255)),
            (new Color32(250, 205, 140, 255), new Color32(255, 250, 235, 255)),
            (new Color32(150, 220, 210, 255), new Color32(240, 255, 250, 255)),
        };
        static readonly (Color baseC, Color dot)[] vivid =
        {
            (new Color32(255, 70, 120, 255), new Color32(255, 225, 90, 255)),
            (new Color32(60, 120, 255, 255), new Color32(120, 255, 230, 255)),
            (new Color32(255, 110, 30, 255), new Color32(255, 240, 120, 255)),
            (new Color32(150, 50, 230, 255), new Color32(255, 140, 220, 255)),
            (new Color32(20, 190, 140, 255), new Color32(230, 255, 110, 255)),
            (new Color32(235, 40, 60, 255), new Color32(255, 200, 220, 255)),
        };

        public Image baseImg;
        public RawImage dots;
        float speed = 1f, targetSpeed = 1f;
        Color fromBase, fromDot, toBase, toDot;
        float blend = 1f;
        int lastPalette = -1;
        const float tileUnits = 520f;
        Animator anim;

        void Awake()
        {
            anim = GetComponent<Animator>();
            // dot size: one tile of the mask covers 520 canvas units (the Animator only moves x/y)
            var r = ((RectTransform)transform).rect;
            dots.uvRect = new Rect(0, 0, r.width / tileUnits, r.height / tileUnits);
            var p = calm[Random.Range(0, calm.Length)];
            toBase = fromBase = p.baseC; toDot = fromDot = p.dot;
            baseImg.color = toBase; dots.color = toDot;
            SetMood(0, true);
        }
        /// <summary>mood 0 = calm/slow ... 3 = fast/vivid. Picks a new palette every call.</summary>
        public void SetMood(int mood, bool instant = false)
        {
            mood = Mathf.Clamp(mood, 0, 3);
            float vivT = mood / 3f;
            int idx;
            do { idx = Random.Range(0, calm.Length); } while (idx == lastPalette && calm.Length > 1);
            lastPalette = idx;
            var c = calm[idx]; var v = vivid[idx];
            fromBase = baseImg.color; fromDot = dots.color;
            toBase = Color.Lerp(c.baseC, v.baseC, vivT);
            toDot = Color.Lerp(c.dot, v.dot, vivT);
            targetSpeed = Mathf.Lerp(1f, 4f, vivT); // Animator speed: 1 = calm drift of Dots_Drift
            blend = instant ? 1f : 0f;
            if (instant) { baseImg.color = toBase; dots.color = toDot; speed = targetSpeed; }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            speed = Mathf.Lerp(speed, targetSpeed, dt * 1.5f);
            if (anim != null) anim.speed = speed;
            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + dt / 1.8f);
                float t = Ease.InOutCubic(blend);
                baseImg.color = Color.Lerp(fromBase, toBase, t);
                dots.color = Color.Lerp(fromDot, toDot, t);
            }
        }
    }
}
