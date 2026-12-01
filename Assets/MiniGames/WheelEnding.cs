using UnityEngine;

namespace Terry.MiniGames
{
    internal sealed class WheelEnding
    {
        enum Phase { Fall, Discovery, Run, Watch, Approach, Black, Lamp, Board }
        Phase phase;
        float elapsed;
        readonly AbandonedPark park;
        readonly Camera camera;
        readonly AudioSource sound;
        readonly Transform friend;
        readonly Vector3 release, floor;
        Transform terry;
        Renderer terryCard;
        GUIStyle caption;

        public WheelEnding(AbandonedPark park, Camera camera, AudioSource sound)
        {
            this.park = park;
            this.camera = camera;
            this.sound = sound;
            Bounds cabin = park.door.bounds;
            // Project the doorway onto the foreground so the cutout emerges at the door
            // but stays in front of the desk throughout the fall.
            float frontZ = Mathf.Min(park.console.bounds.min.z, park.investigator.bounds.min.z) - .18f;
            Ray doorwayRay = camera.ViewportPointToRay(camera.WorldToViewportPoint(cabin.center + Vector3.up * .13f));
            release = doorwayRay.GetPoint((frontZ - doorwayRay.origin.z) / doorwayRay.direction.z);
            floor = new Vector3(release.x - .86f, park.investigator.bounds.min.y + .24f, frontZ - .06f);
            friend = park.MakeCard("Friend in cabin", park.remains, .52f, release).transform;
            friend.localScale *= .5f;
            friend.rotation = Quaternion.Euler(0, 0, 71);
        }

        void Enter(Phase next)
        {
            phase = next;
            elapsed = 0;
        }

        void RevealTerry()
        {
            foreach (var source in park.GetComponentsInChildren<AudioSource>()) source.Stop();
            Bounds hero = park.investigator.bounds;
            const float height = 3.3f;
            float depth = camera.WorldToViewportPoint(hero.center + Vector3.forward * .08f).z;
            Vector3 position = camera.ViewportToWorldPoint(new Vector3(.98f, .5f, depth));
            position.x -= height * park.nightTerry.width / park.nightTerry.height * .5f;
            position.y = hero.min.y + height * .5f;
            position.z = hero.center.z + .08f;
            terryCard = park.MakeCard("Terry at the wheel", park.nightTerry, height, position);
            terry = terryCard.transform;
            Enter(Phase.Watch);
        }

        public bool Advance(float dt, bool keyDown)
        {
            elapsed += dt;
            switch (phase)
            {
                case Phase.Fall:
                    float t = Mathf.Clamp01((elapsed - .18f) / .86f);
                    Vector3 pos = Vector3.Lerp(release, floor, t);
                    pos.y += .44f * Mathf.Sin(Mathf.PI * t);
                    friend.position = pos;
                    friend.localScale = new Vector3(.52f * park.remains.width / park.remains.height, .52f, 1)
                        * Mathf.Lerp(.5f, 1, t);
                    friend.rotation = Quaternion.Euler(0, 0, Mathf.Lerp(71, -3, t));
                    if (elapsed >= 3.4f) Enter(Phase.Discovery);
                    break;
                case Phase.Discovery:
                    if (elapsed >= 4) Enter(Phase.Run);
                    break;
                case Phase.Run:
                    if (keyDown) RevealTerry();
                    break;
                case Phase.Watch:
                    if (elapsed >= 1.6f)
                    {
                        sound.clip = park.contactNoise;
                        sound.loop = true;
                        sound.volume = .23f;
                        sound.Play();
                        Enter(Phase.Approach);
                    }
                    break;
                case Phase.Approach:
                    terry.position += Vector3.left * (2.25f * dt);
                    terry.rotation = Quaternion.Euler(0, 0, 1.8f * Mathf.Sin(elapsed * 6));
                    if (terryCard.bounds.min.x <= park.investigator.bounds.max.x)
                    {
                        sound.Stop();
                        sound.loop = false;
                        Enter(Phase.Black);
                    }
                    break;
                case Phase.Black:
                    if (elapsed >= 1.25f)
                    {
                        sound.clip = park.musicBox;
                        sound.volume = .38f;
                        sound.Play();
                        Enter(Phase.Lamp);
                    }
                    break;
                case Phase.Lamp:
                    if (elapsed >= 4.5f) Enter(Phase.Board);
                    break;
                case Phase.Board:
                    return elapsed >= 6;
            }
            return false;
        }

        public void Draw()
        {
            if (phase == Phase.Fall || phase == Phase.Watch || phase == Phase.Approach) return;
            Rect screen = new Rect(0, 0, Screen.width, Screen.height);
            Color original = GUI.color;
            GUI.depth = -200;
            GUI.color = Color.black;
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (phase == Phase.Discovery || phase == Phase.Run)
            {
                bool found = phase == Phase.Discovery;
                caption ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                caption.fontSize = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(screen.width / 23, screen.height / 14)));
                caption.normal.textColor = Color.white;
                if (found) GUI.DrawTexture(new Rect(screen.width*.13f, screen.height*.27f, screen.width*.74f, screen.height*.46f),
                    park.remains, ScaleMode.ScaleToFit);
                GUI.Label(found ? new Rect(0, screen.height*.10f, screen.width, screen.height*.16f) : screen,
                    found ? "Вы нашли своего друга!" : "Я должен бежать отсюда!", caption);
            }
            else if (phase == Phase.Lamp || phase == Phase.Board)
            {
                float light = phase == Phase.Board ? 1f : Mathf.SmoothStep(0, 1, elapsed / 4.5f);
                GUI.color = new Color(1, 1, 1, light);
                GUI.DrawTexture(screen, park.missingBoard, ScaleMode.ScaleToFit, true);
            }
            GUI.color = original;
        }
    }
}
