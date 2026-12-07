using System.Collections.Generic;
using PhotoMania.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>A constant stream of chevrons drifting right (>>>>), on a pastel strip. raw shows Chevron.png tiled.</summary>
    public class ArrowStream : MonoBehaviour
    {
        public RawImage raw;
        public float speed = 0.35f;
        float off;
        void Update()
        {
            off -= Time.unscaledDeltaTime * speed;
            var r = raw.rectTransform.rect;
            float tiles = r.width / Mathf.Max(1f, r.height);
            raw.uvRect = new Rect(off % 1f, 0, tiles, 1);
        }
    }
}
