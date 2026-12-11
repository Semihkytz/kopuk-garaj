using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public class BayTerminal : Interactable
    {
        public Bay bay;
        public TextMesh screen;
        float confirmUntil;
        public override string Prompt
        {
            get
            {
                if (!bay.Unlocked) return "2. bölme kilitli: yönetim panelinden aç";
                var c = bay.car;
                if (!c) return $"{bay.index + 1}. bölme boş";
                if (c.state != CarAgent.State.InBay) return "Araç bölmeye giriyor";
                return $"Aracı teslim et · {c.customer} (temizlik %{Mathf.RoundToInt(c.wash.metrics.clean * 100)})";
            }
        }
        public override void Interact(PlayerController p)
        {
            var c = bay.car;
            if (!c || c.state != CarAgent.State.InBay) return;
            c.wash.Measure();
            if (c.wash.metrics.clean < Defs.Services[c.service].clean * 0.75f && Time.time > confirmUntil)
            {
                confirmUntil = Time.time + 4f;
                UIManager.I.Toast("Araç henüz yeterince temiz değil. Yine de teslim etmek için tekrar E'ye bas.");
                return;
            }
            confirmUntil = 0;
            GameManager.I.Deliver(bay);
        }
        public void Refresh()
        {
            if (!screen) return;
            if (!bay.Unlocked) { screen.text = $"BÖLME {bay.index + 1}\n\nKİLİTLİ"; return; }
            var c = bay.car;
            if (!c) { screen.text = $"BÖLME {bay.index + 1}\n\nBOŞ\nSıradaki araç bekleniyor"; return; }
            var sv = Defs.Services[c.service];
            if (c.state != CarAgent.State.InBay) { screen.text = $"BÖLME {bay.index + 1}\n{sv.name}\n{c.customer}\nAraç giriyor..."; return; }
            string tm = (c.timeLeft < 0 ? "+" : "") + Defs.MinSec(Mathf.Abs(c.timeLeft));
            screen.text = $"BÖLME {bay.index + 1} · {c.plate}\n{sv.name}\nTemizlik %{Mathf.RoundToInt(c.wash.metrics.clean * 100)} / hedef %{Mathf.RoundToInt(sv.clean * 100)}\nSüre {tm}   {Defs.TL(c.price)}\nBitince E ile teslim et";
        }
    }
}
