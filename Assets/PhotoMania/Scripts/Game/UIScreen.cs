using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    /// <summary>A screen under Canvas/Screens. GameApp turns one on at a time.</summary>
    public abstract class UIScreen : MonoBehaviour
    {
        protected GameApp App => GameApp.I;
        public virtual void OnShow() { }
        public virtual void OnHide() { }
    }
}
