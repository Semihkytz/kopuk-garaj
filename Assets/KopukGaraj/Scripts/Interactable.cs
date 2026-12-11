using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public abstract class Interactable : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public abstract void Interact(PlayerController p);
        /// E basılı tutularak yapılan işler için (iç temizlik gibi)
        public virtual bool Holdable => false;
        public virtual void Hold(PlayerController p, float dt) { }
        public virtual void Release() { }
    }
}
