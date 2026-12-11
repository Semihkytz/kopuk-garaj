using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public class SupplyShelf : Interactable
    {
        public Transform[] rows = new Transform[3];
        readonly List<GameObject> items = new List<GameObject>();
        public override string Prompt => PlayerController.I && PlayerController.I.carried
            ? $"{Defs.Supplies[PlayerController.I.carried.type].name} kolisini rafa diz" : "Malzeme rafı";
        public override void Interact(PlayerController p)
        {
            if (!p.carried) { UIManager.I.Toast("Rafı doldurmak için teslimat alanından bir koli getir.", true); return; }
            var box = p.carried; p.carried = null;
            if (Net.IsClient)
            {
                // stoğu kurucu artırır; koli şimdiden elden çıkar
                NetSync.Req(NetSync.R.BoxShelf, box.netId);
                box.gameObject.SetActive(false);
                AudioFx.Play("thud");
                return;
            }
            Stock(box);
        }

        /// Koliyi rafa dizer: stok artar, koli kaybolur
        public void Stock(SupplyBox box)
        {
            int t = box.type;
            GameManager.I.save.stock[t] += Defs.Supplies[t].pack;
            NetSync.BoxGone(box);
            Destroy(box.gameObject);
            AudioFx.Play("thud");
            Refresh(); GameManager.I.Save();
            NetSync.Toast($"{Defs.Supplies[t].name} rafa dizildi.", true);
        }
        public void Refresh()
        {
            foreach (var i in items) Destroy(i);
            items.Clear();
            var A = GameAssets.I; var s = GameManager.I.save;
            for (int k = 0; k < 3; k++)
            {
                int n = Mathf.Min(14, Mathf.CeilToInt(s.stock[k] / Defs.Supplies[k].pack * 3f));
                for (int i = 0; i < n; i++)
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(b.GetComponent<Collider>());
                    b.transform.SetParent(rows[k], false);
                    float h = k == 2 ? 0.12f : (k == 0 ? 0.34f : 0.3f), r = k == 1 ? 0.17f : 0.22f;
                    b.transform.localScale = new Vector3(r, h / 2, r);
                    b.transform.localPosition = new Vector3((i % 2 == 0 ? -0.12f : 0.12f), h / 2 + 0.03f, -1.8f + (i / 2) * 0.55f + (i % 2) * 0.2f);
                    var rend = b.GetComponent<Renderer>(); rend.sharedMaterial = A.bottle;
                    var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", Defs.Supplies[k].color); rend.SetPropertyBlock(mpb);
                    items.Add(b);
                }
            }
        }
    }
}
