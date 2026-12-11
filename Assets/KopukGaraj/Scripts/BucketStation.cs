using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public class BucketStation : Interactable
    {
        public override string Prompt => ToolController.I && ToolController.I.mittDirt > 0.02f ? "Eldiveni kovada çalkala" : "Kovalar: sabunlu su ve durulama";
        public override void Interact(PlayerController p) => ToolController.I.RinseMitt();
    }
}
