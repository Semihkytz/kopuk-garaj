using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public class PCTerminal : Interactable
    {
        public override string Prompt => "Bilgisayarı kullan";
        public override void Interact(PlayerController p) => UIManager.I.OpenPC();
    }
}
