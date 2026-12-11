using UnityEngine;

namespace KopukGaraj
{
    /// İç temizlik noktası: aracın kapı ya da bagaj yanında E basılı tutularak süpürme ve silme yapılır.
    public class InteriorSpot : Interactable
    {
        public CarAgent car;
        public int task;
        static AudioSource vacuum;
        float holdT;

        public static void CreateFor(CarAgent car)
        {
            float w = car.width / 2f, l = car.length / 2f;
            var spots = new[] { new Vector3(-w - 0.25f, 0.9f, l * 0.15f), new Vector3(w + 0.25f, 0.9f, l * 0.15f), new Vector3(0, 0.9f, -l - 0.3f) };
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("IcTemizlik" + i);
                go.transform.SetParent(car.transform, false);
                go.transform.localPosition = spots[i];
                var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = i < 2 ? new Vector3(0.6f, 1.2f, 1.2f) : new Vector3(1.2f, 1.0f, 0.6f);
                var s = go.AddComponent<InteriorSpot>(); s.car = car; s.task = i;
            }
        }

        float Need => Defs.InteriorTasks[task].seconds;
        bool Done => car.interiorProgress[task] >= Need;

        public override bool Holdable => !Done;
        public override string Prompt => Done
            ? $"{Defs.InteriorTasks[task].name}: tamam"
            : $"Basılı tut: {Defs.InteriorTasks[task].name} (%{Mathf.RoundToInt(car.interiorProgress[task] / Need * 100)})";

        public override void Interact(PlayerController p) { }

        public override void Hold(PlayerController p, float dt)
        {
            if (Done || car.state != CarAgent.State.InBay) return;
            car.interiorProgress[task] = Mathf.Min(Need, car.interiorProgress[task] + dt);
            car.lastTouch = Time.time;
            NetSync.Interior(car, task);
            holdT = 0.15f;
            if (!vacuum)
            {
                var go = new GameObject("SupurgeSesi"); DontDestroyOnLoad(go);
                vacuum = AudioFx.Loop(go, AudioFx.Vacuum, 0, 0);
            }
            vacuum.volume = 0.22f;
            if (Done) { AudioFx.Play("click"); UIManager.I.Toast($"{Defs.InteriorTasks[task].name}: tamamlandı.", true); }
        }

        void Update()
        {
            if (holdT > 0) { holdT -= Time.deltaTime; if (holdT <= 0 && vacuum) vacuum.volume = 0; }
        }
    }
}
