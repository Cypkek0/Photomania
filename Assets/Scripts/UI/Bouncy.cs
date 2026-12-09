using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>Springy hover / press scale, comic style. Leaves the scale alone while idle, so tweens (pop-ins) still work.</summary>
    public class Bouncy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public float hoverScale = 1.06f, pressScale = 0.93f;
        [Tooltip("Resting size, e.g. the selected color swatch is a bit bigger.")]
        public float rest = 1f;
        [Tooltip("Play the click sound when clicked (buttons).")]
        public bool clickSound = true;
        float target = 1f, vel, cur = 1f;
        bool over, settled = true;

        public void OnPointerEnter(PointerEventData e) { over = true; Aim(hoverScale); }
        public void OnPointerExit(PointerEventData e) { over = false; Aim(1f); }
        public void OnPointerDown(PointerEventData e) { Aim(pressScale); }
        public void OnPointerUp(PointerEventData e) { Aim(over ? hoverScale : 1f); }
        public void OnPointerClick(PointerEventData e)
        {
            if (!clickSound) return;
            var b = GetComponent<Selectable>();
            if (b == null || b.IsInteractable()) Sfx.Click();
        }

        public void SetRest(float r)
        {
            rest = r;
            if (settled) transform.localScale = new Vector3(r, r, 1);
        }

        void Aim(float t)
        {
            if (settled) { cur = transform.localScale.x / Mathf.Max(0.01f, rest); vel = 0; }
            target = t;
            settled = false;
        }

        void OnDisable() { cur = target = 1f; vel = 0; settled = true; over = false; }

        void Update()
        {
            if (settled) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float f = (target - cur) * 400f - vel * 18f;
            vel += f * dt; cur += vel * dt;
            if (target == 1f && Mathf.Abs(cur - 1f) < 0.002f && Mathf.Abs(vel) < 0.02f) { cur = 1f; vel = 0; settled = true; }
            transform.localScale = new Vector3(cur * rest, cur * rest, 1);
        }

        public void Kick(float amount = 0.25f) { Aim(target); vel += amount * 20f; }
    }
}
