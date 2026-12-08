using UnityEngine;

namespace Terry.MiniGames
{
    public sealed class ServiceShift : MonoBehaviour
    {
        // Terry, Larry, Kesha, Savely, Umi, Klyk and God.
        public Transform[] cast;
        public Renderer[] cutouts;
        public AudioClip juggling, accordion, brass, birthday;
        static readonly int[] Layers = { 0, 0, 1, 1, 1, 1, 2 };
        static readonly float[] Slots = { .09f, .79f, .36f, .63f, .22f, .40f, .92f };
        enum Phase { Service, Message, Return, Gathering }
        Phase phase;
        bool[] repaired;
        Quaternion[] rest;
        Vector3[] starts, contacts;
        AudioClip[] signals;
        Transform technician;
        AudioSource effects, music;
        Camera stage;
        int target = -1, count;
        float elapsed;
        GUIStyle caption;

        public bool ControlsLocked => phase == Phase.Message || phase == Phase.Gathering;

        public void Begin(Transform player, Camera camera, AudioSource show, AudioSource background)
        {
            technician = player; stage = camera; effects = show; music = background;
            repaired = new bool[cast.Length];
            rest = System.Array.ConvertAll(cast, t => t.localRotation);
            signals = new[] { juggling, accordion, ParkNightShift.CreateCue(ParkMascot.Kesha),
                ParkNightShift.CreateWarning(false), ParkNightShift.CreateCue(ParkMascot.Umi),
                ParkNightShift.CreateWarning(true), brass };
        }

        public void Visit(int layer, float x, bool interact)
        {
            target = -1;
            if (phase != Phase.Service) return;
            float nearest = 1.55f;
            for (int i = 0; i < cast.Length; i++)
            {
                float distance = Mathf.Abs(cutouts[i].bounds.center.x - x);
                if (repaired[i] || Layers[i] != layer || distance >= nearest) continue;
                target = i;
                nearest = distance;
            }
            if (!interact || target < 0) return;
            repaired[target] = true;
            effects.PlayOneShot(signals[target], .60f);
            count++;
            target = -1;
            if (count == cast.Length) phase = Phase.Message;
        }

        void LateUpdate()
        {
            if (repaired == null || phase == Phase.Gathering) return;
            for (int i=0; i<cast.Length; i++)
                if (repaired[i]) cast[i].localRotation = rest[i] * Quaternion.Euler(0,0,
                    2.8f * Mathf.Sin(Time.unscaledTime*(1.4f+i*.12f)+i));
        }

        public bool AtExit(int layer, float x, float center) =>
            phase == Phase.Return && layer == 0 && Mathf.Abs(x-center) < 6.7f;

        public void Gather()
        {
            phase = Phase.Gathering;
            elapsed = 0;
            music.Stop();
            effects.Stop();
            music.clip = birthday;
            music.volume = .40f;
            music.pitch = 1;
            music.loop = true;
            starts = new Vector3[cast.Length];
            contacts = new Vector3[cast.Length];
            Bounds hero = technician.GetComponentInChildren<Renderer>().bounds;
            for (int i=0; i<cast.Length; i++)
            {
                cast[i].localRotation = rest[i];
                float z = hero.center.z + .2f + .11f*i;
                float depth = stage.WorldToViewportPoint(new Vector3(hero.center.x,hero.center.y,z)).z;
                float x = stage.ViewportToWorldPoint(new Vector3(Slots[i],.5f,depth)).x;
                // Stagger the rows so birds and shorter figures remain visible.
                float feet = hero.min.y + (i==2 || i==3 ? 1.6f : .03f*i);
                Bounds b = cutouts[i].bounds;
                starts[i] = cast[i].position + new Vector3(x-b.center.x,feet-b.min.y,z-b.center.z);
                cast[i].position = starts[i];
                float side = Mathf.Sign(x-hero.center.x);
                float touchX = hero.center.x + side*(hero.extents.x*.6f+b.extents.x*.67f);
                contacts[i] = starts[i]+Vector3.right*(touchX-x);
            }
        }

        public bool Advance(float dt, bool anyKey, ref float facing)
        {
            if (phase == Phase.Message)
            {
                if (anyKey) phase = Phase.Return;
                return false;
            }
            float previous = elapsed;
            elapsed += dt;
            if (previous < 2 && elapsed >= 2) music.Play();
            float warp = Mathf.Clamp01((elapsed-7)/7);
            music.pitch = 1 - .41f*warp + .035f*warp*Mathf.Sin(elapsed*5.7f);
            if (elapsed < 10) return false;
            float approach = Mathf.Clamp01((elapsed-10)/5);
            facing = approach < .20f || (approach >= .46f && approach < .72f) ? -1 : 1;
            Vector3 scale = technician.localScale;
            scale.x = Mathf.Abs(scale.x)*facing;
            technician.localScale = scale;
            for (int i=0; i<cast.Length; i++)
            {
                cast[i].position = Vector3.Lerp(starts[i],contacts[i],Mathf.SmoothStep(0,1,approach));
                cast[i].localRotation = rest[i]*Quaternion.Euler(0,0,1.8f*Mathf.Sin(elapsed*4+i));
            }
            return approach >= 1;
        }

        public void Draw(AbandonedPark park)
        {
            if (target >= 0) park.DrawInteractKey(cutouts[target].bounds);
            if (phase != Phase.Message) return;
            var screen = new Rect(0,0,Screen.width,Screen.height);
            GUI.depth = -100;
            GUI.color = Color.black;
            GUI.DrawTexture(screen,Texture2D.whiteTexture);
            GUI.color = Color.white;
            caption ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            caption.fontSize = Mathf.Max(1,Mathf.RoundToInt(38*Mathf.Min(Screen.width/1000f,Screen.height/600f)));
            caption.normal.textColor = Color.white;
            GUI.Label(screen,"Работа сделана, пора покинуть парк",caption);
        }

        void OnDestroy()
        {
            if (signals == null) return;
            for (int i=2; i<=5; i++) Destroy(signals[i]);
        }
    }
}
