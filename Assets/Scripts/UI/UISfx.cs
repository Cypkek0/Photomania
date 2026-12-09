using UnityEngine;

namespace PhotoMania.UI
{
    /// <summary>Sound hooks you can pick in the Inspector: a Button's On Click list, or an Animation Event
    /// in a clip (the event calls a method on the object that has the Animator).</summary>
    public class UISfx : MonoBehaviour
    {
        public void Click() => Sfx.Click();
        public void Pop() => Sfx.Pop();
        public void Tick() => Sfx.Tick();
        public void Whoosh() => Sfx.Whoosh();
    }
}
