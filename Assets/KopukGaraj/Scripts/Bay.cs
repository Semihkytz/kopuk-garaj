using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public class Bay : MonoBehaviour
    {
        public int index;
        public CarAgent car, exiting;
        public RollDoor front, back;
        public BayTerminal terminal;
        public GameObject lockedTape;
        public float foamTime;
        public bool Unlocked => index == 0 || GameManager.I.save.upg[Defs.UpBay2] > 0;
        public void ApplyLock()
        {
            bool u = Unlocked;
            if (front) front.open = u;
            if (back) back.open = u;
            if (lockedTape) lockedTape.SetActive(!u);
        }
    }
}
