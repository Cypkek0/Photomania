using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>Gentle idle wobble for headlines and logos.</summary>
    public class Wobble : MonoBehaviour
    {
        public float angle = 2.5f, speed = 1.6f, bob = 6f;
        float phase;
        Vector2 basePos;
        RectTransform rt;
        void Start() { rt = (RectTransform)transform; basePos = rt.anchoredPosition; phase = UnityEngine.Random.value * 10f; }
        void Update()
        {
            float t = Time.unscaledTime * speed + phase;
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t) * angle);
            rt.anchoredPosition = basePos + new Vector2(0, Mathf.Sin(t * 1.3f) * bob);
        }
        public void Rebase() { if (rt != null) basePos = rt.anchoredPosition; }
    }
}
