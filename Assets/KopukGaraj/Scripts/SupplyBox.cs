using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public class SupplyBox : Interactable
    {
        public int type;
        /// Ortak oyunda koli numarası
        public ushort netId;
        public override string Prompt => $"{Defs.Supplies[type].name} kolisini al";
        public override void Interact(PlayerController p)
        {
            if (p.carried) { UIManager.I.Toast("Elin dolu. Önce taşıdığın koliyi rafa diz ya da Q ile bırak."); return; }
            // ortak oyunda koliyi kurucu verir (iki kişi aynı koliye uzanabilir)
            if (Net.IsClient) { NetSync.Req(NetSync.R.BoxPick, netId); return; }
            GameManager.I.boxes.Remove(this);
            p.Carry(this);
            AudioFx.Play("thud", 0.6f);
            NetSync.BoxCarried(this, Net.LocalId);
        }
    }
}
