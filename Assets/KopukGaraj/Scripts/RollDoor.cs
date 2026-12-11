using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public class RollDoor : MonoBehaviour
    {
        public Transform panel;
        public Collider blocker;
        public bool open = true;
        float k = 1;
        bool lastOpen = true;
        void Update()
        {
            if (open != lastOpen)
            {
                lastOpen = open;
                // panjur makarası: metal lamellerin tıkırtısı ve sonda gümleme
                if (Time.timeSinceLevelLoad > 2f && panel) AudioFx.PlayAt(AudioFx.DoorRoll, panel.position + Vector3.up * 1.2f, 0.75f, 0.95f + Random.value * 0.1f, 2f, 40f);
            }
            k = Mathf.MoveTowards(k, open ? 1 : 0, Time.deltaTime * 0.6f);
            if (panel) { var s = panel.localScale; s.y = Mathf.Max(0.02f, 3.3f * (1 - k)); panel.localScale = s; var p = panel.localPosition; p.y = 3.3f - s.y / 2f; panel.localPosition = p; }
            if (blocker) blocker.enabled = k < 0.5f;
        }
    }
}
