using UnityEngine;

namespace Terry.MiniGames
{
    public sealed class BirdIncident : MonoBehaviour
    {
        public Texture2D terryFace;
        public AudioClip childSobs, staticNoise, jumpscare;
        public Shader distortion;
        const float Rise = 10f, Stare = 3f;
        enum Phase { Waiting, Noise, Face, Rush, Done }
        Phase phase;
        float elapsed;
        Camera stage;
        AudioSource sound;
        AudioSource crying;
        Material filter;
        RenderTexture capture, distorted, previous;
        public bool Playing => phase != Phase.Waiting;

        public void StartCrying(AudioSource stageAudio)
        {
            crying = gameObject.AddComponent<AudioSource>();
            crying.outputAudioMixerGroup = stageAudio.outputAudioMixerGroup;
            crying.clip = childSobs;
            crying.loop = true;
            crying.volume = 0;
            crying.Play();
        }

        public void UpdateCrying(float pathDistance, float dt)
        {
            float proximity = 1f / (1f + pathDistance * .09f);
            float gain = .65f * proximity * proximity;
            crying.volume = Mathf.Lerp(crying.volume, gain, 1 - Mathf.Exp(-5 * dt));
        }

        public void Begin(Camera camera, AudioSource source)
        {
            crying.Stop();
            stage = camera;
            sound = source;
            sound.Stop();
            sound.clip = staticNoise;
            sound.loop = true;
            sound.volume = 0;
            sound.Play();
            filter = new Material(distortion);
            phase = Phase.Noise;
        }

        public bool Advance(float dt)
        {
            elapsed += dt;
            switch (phase)
            {
                case Phase.Noise:
                    float rise = Mathf.Clamp01(elapsed / Rise);
                    sound.volume = .32f * Mathf.SmoothStep(0, 1, rise);
                    if (rise >= 1)
                    {
                        sound.Stop();
                        sound.loop = false;
                        ReleaseFrame();
                        elapsed = 0;
                        phase = Phase.Face;
                    }
                    else if (rise > .5f)
                    {
                        if (!capture)
                        {
                            previous = stage.targetTexture;
                            capture = RenderTexture.GetTemporary(stage.pixelWidth, stage.pixelHeight, 24);
                            distorted = RenderTexture.GetTemporary(capture.width, capture.height, 0);
                            stage.targetTexture = capture;
                        }
                        filter.SetFloat("_Strength", (rise - .5f) * 2);
                        filter.SetFloat("_Seconds", elapsed);
                    }
                    break;
                case Phase.Face:
                    if (elapsed < Stare) break;
                    sound.volume = .36f;
                    sound.PlayOneShot(jumpscare);
                    elapsed = 0;
                    phase = Phase.Rush;
                    break;
                case Phase.Rush:
                    if (elapsed >= jumpscare.length) phase = Phase.Done;
                    break;
            }
            return phase == Phase.Done;
        }

        public void Draw()
        {
            GUI.depth = -200;
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            if (phase == Phase.Noise)
            {
                if (!capture) return;
                var active = RenderTexture.active;
                Graphics.Blit(capture, distorted, filter);
                RenderTexture.active = active;
                GUI.DrawTexture(screen, distorted, ScaleMode.StretchToFill, false);
                return;
            }
            GUI.color = Color.black;
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = Color.white;
            float zoom = phase == Phase.Rush ? Mathf.SmoothStep(0, 1, elapsed / .48f) : 0;
            float size = Screen.height * Mathf.Lerp(.76f, 2.45f, zoom);
            var center = screen.center;
            var original = GUI.matrix;
            if (phase == Phase.Rush)
            {
                // The portrait fills the view here, so apply recoil in screen space.
                float impact = Mathf.Exp(-7f * elapsed);
                float kick = impact * Mathf.Sin(29f * elapsed);
                center += Screen.height * new Vector2(.105f * kick, -.072f * impact * Mathf.Sin(36f * elapsed));
                GUIUtility.RotateAroundPivot(10f * kick, center);
            }
            GUI.DrawTexture(new Rect(center.x - size / 2, center.y - size / 2, size, size), terryFace, ScaleMode.ScaleToFit);
            GUI.matrix = original;
        }

        void ReleaseFrame()
        {
            if (!capture) return;
            stage.targetTexture = previous;
            RenderTexture.ReleaseTemporary(capture);
            RenderTexture.ReleaseTemporary(distorted);
            capture = distorted = null;
        }

        void OnDisable()
        {
            ReleaseFrame();
            if (filter) Destroy(filter);
        }
    }
}
