using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public class OpenSign : Interactable
    {
        public TextMesh text;
        public Renderer panel;
        public TextMesh pylonText;
        public override string Prompt => GameManager.I.open ? "Dükkânı kapat" : (GameManager.I.clock >= 20 * 60 ? "Bugünün mesaisi bitti" : "Dükkânı aç");
        public override void Interact(PlayerController p) => GameManager.I.ToggleOpen();
        public void Refresh()
        {
            bool open = GameManager.I.open;
            var c = open ? new Color(0.38f, 0.83f, 0.57f) : new Color(1f, 0.36f, 0.36f);
            if (text) { text.text = open ? "AÇIK" : "KAPALI"; text.color = c; }
            if (pylonText) { pylonText.text = open ? "AÇIK" : "KAPALI"; pylonText.color = c; }
            if (panel) { var mpb = new MaterialPropertyBlock(); mpb.SetColor("_EmissionColor", c * 1.5f); mpb.SetColor("_BaseColor", c * 0.2f); panel.SetPropertyBlock(mpb); }
        }
    }
}
