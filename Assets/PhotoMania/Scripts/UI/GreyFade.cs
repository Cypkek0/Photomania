using System.Collections.Generic;
using PhotoMania.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>Whole-screen greytone via the scene's global URP volume (used when a round is missed).</summary>
    public class GreyFade : MonoBehaviour
    {
        ColorAdjustments adj;
        float cur, target;

        void Awake()
        {
            // the Volume's profile asset (GreyVolumeProfile) is copied on first access, so runtime changes never touch the asset
            GetComponent<Volume>().profile.TryGet(out adj);
        }
        public void SetGrey(bool grey) => target = grey ? 1f : 0f;

        void Update()
        {
            cur = Mathf.MoveTowards(cur, target, Time.unscaledDeltaTime / 1.2f);
            if (adj == null) return;
            adj.saturation.value = -100f * Ease.InOutCubic(cur);
            adj.postExposure.value = -0.35f * cur;
        }
    }
}
