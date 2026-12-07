using UnityEngine;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    /// <summary>A framed photo on a pastel card with a little tag (Frame_Target / Frame_Yours in the match screen).</summary>
    public class PhotoFrame : MonoBehaviour
    {
        public RawImage Raw;
        public CanvasGroup Group;
        public RectTransform Rt => (RectTransform)transform;
        const float Pad = 14f;

        /// <summary>Frame size so the whole picture fits inside box (aspect = w/h of the picture).</summary>
        public static Vector2 Fit(Vector2 box, float aspect)
        {
            float w = box.x - Pad * 2, h = box.y - Pad * 2;
            if (w / h > aspect) w = h * aspect; else h = w / aspect;
            return new Vector2(w + Pad * 2, h + Pad * 2);
        }

        public void SetTexture(Texture t) { Raw.texture = t; }
    }
}
