using System;
using UnityEngine;

namespace Terry.MiniGames
{
    public sealed class ParkWalk : MonoBehaviour
    {
        [Header("Сцена")]
        [SerializeField] Transform child;
        [SerializeField] Camera stageCamera;
        [SerializeField] InnerPark innerPark;
        [SerializeField] Renderer entranceArch;
        [SerializeField] RidePark ridePark;
        int layer, destinationLayer;
        bool changingLayer;
        float curtainTime, cameraRestY;
        const float CloseTime = 0.45f, BlackoutTime = 0.12f;
        Renderer LeftStage => layer switch { 0 => tent, 1 => innerPark.aviary, _ => ridePark.wheelMeadow };
        Renderer RightStage => layer switch { 0 => grotto, 1 => innerPark.moonStage, _ => ridePark.elephantStage };
        Renderer Gate => layer switch { 0 => entranceArch, 1 => innerPark.arch, _ => ridePark.arch };
        float LayerHeight => layer switch { 0 => 0, 1 => innerPark.transform.localPosition.y, _ => ridePark.transform.localPosition.y };
        bool AtGate => Mathf.Abs(child.position.x - Gate.bounds.center.x) < 1.15f;
        [SerializeField] Renderer tent, entrance, grotto;
        [SerializeField] Transform ball;
        [SerializeField] Transform[] notes;
        [SerializeField] int day = 1;
        [SerializeField] string nextNightTitle = "Вторая ночь";
        [Header("Прогулка")]
        [SerializeField, Min(0.1f)] float walkSpeed = 3.4f;
        [SerializeField, Min(0.1f)] float watchRadius = 3.4f;
        [Header("Звук")]
        [UnityEngine.Serialization.FormerlySerializedAs("music")]
        [SerializeField] AudioSource showAudio;
        [SerializeField] AudioSource backgroundMusic;
        [SerializeField] AudioClip[] melodies;

        Vector3 spawn, childScale, ballStart;
        Quaternion childRotation;
        Vector3[] noteStarts;
        const float ViewWidth = 1000f;
        const float ViewHeight = 600f;
        const float WatchTime = 1.4f;
        const float FadeDuration = 1.5f;
        const float FinalPause = 2.25f;
        float normalVolume, musicGain = 1, fadeStartsAt;
        float Fade => finished ? Mathf.SmoothStep(0, 1, (ending - fadeStartsAt) / FadeDuration) : 0;

        internal Action OnCompleted { private get; set; }

        readonly bool[] watched = new bool[6];
        static readonly Color Ink = new Color32(49, 32, 28, 255);
        static readonly Color Paper = new Color32(255, 226, 171, 255);
        static readonly Color Gold = new Color32(246, 178, 78, 255);
        GUIStyle label;
        float gait, facing = 1, watchSeconds, ending;
        int activeShow = -1;
        bool finished;
        bool showingIntro = true;
        int introStartFrame;
        int visitedShows;

        BirdIncident incident;
        ServiceShift service;
        AbandonedPark abandoned;

        void Start()
        {
            incident = GetComponent<BirdIncident>();
            abandoned = GetComponent<AbandonedPark>();
            service = GetComponent<ServiceShift>();
            cameraRestY = stageCamera.transform.localPosition.y;
            spawn = child.localPosition;
            childScale = child.localScale;
            childRotation = child.localRotation;
            ballStart = ball.localPosition;
            noteStarts = Array.ConvertAll(notes, note => note.localPosition);
            var listener = stageCamera.GetComponent<AudioListener>();
            listener.enabled = !Array.Exists(FindObjectsByType<AudioListener>(FindObjectsSortMode.None),
                other => other != listener && other.isActiveAndEnabled);
            normalVolume = backgroundMusic.volume;
            introStartFrame = Time.frameCount;
        }

        void GoToNextNight()
        {
            var callback = OnCompleted;
            OnCompleted = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            if (callback != null) callback();
            else ParkNightShift.StartFromMenu(day + 1);
        }

        void Update()
        {
            if (ParkSkipInput.Pressed)
            {
                GoToNextNight();
                return;
            }
            if (showingIntro)
            {
                if (Time.frameCount > introStartFrame && Input.anyKeyDown)
                    StartWalk();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            if (service && service.ControlsLocked)
            {
                if (service.Advance(dt, Input.anyKeyDown, ref facing)) GoToNextNight();
                return;
            }
            if (abandoned && abandoned.Ending != null)
            {
                if (abandoned.Ending.Advance(dt, Input.anyKeyDown))
                    GoToNextNight();
                return;
            }
            if (incident && incident.Playing)
            {
                if (incident.Advance(dt))
                    GoToNextNight();
                return;
            }
            if (finished) ending += dt;
            float targetGain = showAudio.isPlaying ? 0.23f : 1f;
            musicGain = Mathf.MoveTowards(musicGain, targetGain, dt * (targetGain < musicGain ? 8f : 1.3f));
            backgroundMusic.volume = normalVolume * musicGain * (1 - Fade);
            if (finished)
            {
                if (ending < fadeStartsAt + FadeDuration) return;
                if (backgroundMusic.isPlaying) backgroundMusic.Stop();
                if (OnCompleted != null)
                    GoToNextNight();
                else if (Input.GetKeyDown(KeyCode.Return))
                {
                    Array.Clear(watched, 0, watched.Length);
                    visitedShows = 0;
                    layer = 0;
                    child.localPosition = spawn;
                    child.localRotation = childRotation;
                    child.localScale = childScale;
                    watchSeconds = ending = gait = 0;
                    musicGain = 1;
                    backgroundMusic.volume = normalVolume;
                    showingIntro = true;
                    introStartFrame = Time.frameCount;
                    activeShow = -1;
                    facing = 1;
                    finished = false;
                }
                return;
            }

            if (abandoned && abandoned.Delivering) return;
            if (changingLayer)
            {
                AdvanceCurtain(dt);
                UpdateCrying(dt);
                return;
            }
            if (service && service.AtExit(layer, child.position.x, entrance.bounds.center.x))
            {
                service.Gather();
                return;
            }
            if (AtGate && layer < 2 && Input.GetKeyDown(KeyCode.W))
            {
                BeginLayerChange(layer + 1);
                return;
            }
            if (AtGate && layer > 0 && Input.GetKeyDown(KeyCode.S))
            {
                BeginLayerChange(layer - 1);
                return;
            }
            int direction = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
                          - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            Walk(direction, dt);
        }

        void StartWalk()
        {
            showingIntro = false;
            backgroundMusic.Play();
            if (incident) incident.StartCrying(showAudio);
            if (service)
            {
                abandoned.StartLighting(stageCamera);
                service.Begin(child, stageCamera, showAudio, backgroundMusic);
            }
            else if (abandoned) abandoned.StartWalk(stageCamera);
        }

        void UpdateCrying(float dt)
        {
            if (!incident) return;
            float aviaryX = innerPark.aviary.bounds.center.x;
            float distance = layer == 1 ? Mathf.Abs(child.position.x - aviaryX) :
                Mathf.Abs(child.position.x - Gate.bounds.center.x) + 10f +
                Mathf.Abs(innerPark.arch.bounds.center.x - aviaryX);
            incident.UpdateCrying(distance, dt);
        }

        void BeginLayerChange(int destination)
        {
            destinationLayer = destination;
            changingLayer = true;
            showAudio.PlayOneShot(innerPark.curtainSlide, .42f);
            curtainTime = 0;
            watchSeconds = 0;
            activeShow = -1;
        }

        void AdvanceCurtain(float dt)
        {
            float previous = curtainTime;
            curtainTime += dt;
            if (previous < CloseTime && curtainTime >= CloseTime)
            {
                layer = destinationLayer;
                Vector3 pos = transform.TransformPoint(spawn + Vector3.up * LayerHeight);
                pos.x = Gate.bounds.center.x;
                child.position = pos;
                child.localRotation = childRotation;
                gait = 0;
                // Always present at least one fully closed frame, including on a long frame.
                curtainTime = CloseTime;
            }
            if (previous < CloseTime + BlackoutTime && curtainTime >= CloseTime + BlackoutTime)
                showAudio.PlayOneShot(innerPark.curtainSlide, .36f);
            changingLayer = curtainTime < CloseTime * 2 + BlackoutTime;
        }

        void Walk(int direction, float dt)
        {
            float previous = child.position.x;
            float x = Mathf.Clamp(previous + direction * walkSpeed * dt,
                LeftStage.bounds.center.x - LeftStage.bounds.extents.x * 0.55f, RightStage.bounds.center.x + RightStage.bounds.extents.x * 0.55f);
            float distance = x - previous;
            if (distance != 0) facing = Mathf.Sign(distance);
            gait = distance == 0 ? 0 : gait + Mathf.Abs(distance) * 4.2f;
            Vector3 pos = child.position;
            pos.x = x;
            pos.y = transform.TransformPoint(spawn + Vector3.up * LayerHeight).y + Mathf.Abs(Mathf.Sin(gait)) * 0.05f;
            child.position = pos;
            child.localScale = Vector3.Scale(childScale, new Vector3(facing, 1, 1));
            child.localRotation = childRotation * Quaternion.Euler(0, 0, Mathf.Sin(gait) * 2.8f);
            if (incident && layer == 1 && backgroundMusic.isPlaying &&
                x < (innerPark.foodCourt.bounds.center.x + innerPark.aviary.bounds.center.x) * .5f)
                backgroundMusic.Stop();
            UpdateCrying(dt);
            if (service) service.Visit(layer, x, Input.GetKeyDown(KeyCode.E));
            else if (abandoned)
            {
                abandoned.Explore(layer, x, Input.GetKeyDown(KeyCode.E));
            }
            else UpdateShow(dt);
        }

        void LateUpdate()
        {
            Vector3 cam = stageCamera.transform.position;
            float halfWidth = (entrance.bounds.center.z - cam.z) *
                Mathf.Tan(stageCamera.fieldOfView * Mathf.Deg2Rad / 2f) * stageCamera.aspect;
            float left = LeftStage.bounds.min.x + halfWidth;
            float right = RightStage.bounds.max.x - halfWidth;
            cam.x = left < right ? Mathf.Clamp(child.position.x, left, right) : (left + right) / 2;
            cam.y = transform.TransformPoint(new Vector3(0, cameraRestY + LayerHeight, 0)).y;
            stageCamera.transform.position = cam;
            if (abandoned)
            {
                abandoned.UpdateLamp(facing);
                return;
            }

            float t = Time.unscaledTime;
            float phase = Mathf.Repeat(t * 0.78f, 1);
            ball.localPosition = ballStart + new Vector3(
                Mathf.Lerp(-1.18f, 1.18f, Mathf.PingPong(t * 0.78f, 1)),
                5.8f * phase * (1 - phase), 0);
            ball.localRotation = Quaternion.Euler(0, 0, -t * 115f);
            for (int i = 0; i < notes.Length; i++)
            {
                phase = Mathf.Repeat(t * 0.6f + i / (float)notes.Length, 1);
                notes[i].localPosition = noteStarts[i] + new Vector3(1.2f * phase, 1.5f * phase, 0);
                notes[i].localRotation = Quaternion.Euler(0, 0, 10 * Mathf.Sin(phase * Mathf.PI * 2));
            }
        }

        void UpdateShow(float dt)
        {
            float x = child.position.x;
            int show = Mathf.Abs(x - LeftStage.bounds.center.x) < watchRadius ? layer * 2 :
                       Mathf.Abs(x - RightStage.bounds.center.x) < watchRadius ? layer * 2 + 1 : -1;
            if (show != activeShow)
            {
                activeShow = show;
                watchSeconds = 0;
            }
            if (show < 0 || watched[show]) return;
            watchSeconds += dt;
            if (watchSeconds < WatchTime) return;
            watched[show] = true;
            visitedShows++;
            if (incident && show == 2)
            {
                incident.Begin(stageCamera, showAudio);
                return;
            }
            AudioClip cue = show switch
            {
                2 => innerPark.birdDuet,
                3 => innerPark.magicMarch,
                4 => ridePark.wheelChime,
                5 => ridePark.brassCall,
                _ => melodies[show]
            };
            showAudio.PlayOneShot(cue, 0.55f);
            finished = visitedShows == watched.Length;
            if (finished)
                fadeStartsAt = Mathf.Max(FinalPause, cue.length - FadeDuration + 0.4f);
        }

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Caption(Rect rect, string text, int size, Color color)
        {
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.normal.textColor = color;
            GUI.Label(rect, text, label);
        }

        void DrawKey(Texture2D key, Vector3 anchor)
        {
            Vector3 pixel = stageCamera.WorldToScreenPoint(anchor);
            float size = Mathf.Min(Screen.width, Screen.height) * .078f;
            GUI.DrawTexture(new Rect(pixel.x - size / 2, Screen.height - pixel.y - size / 2, size, size), key);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (showingIntro)
            {
                GUI.depth = -100;
                var screen = new Rect(0, 0, Screen.width, Screen.height);
                Fill(screen, Color.black);
                label ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset() };
                int size = Mathf.Max(1, Mathf.RoundToInt(44 * Mathf.Min(Screen.width / ViewWidth, Screen.height / ViewHeight)));
                string title = service ? "Загрузи новый код" : abandoned ? "Я должен докопаться до истины" :
                    incident ? "Сегодня птицы громче обычного" : "Посети их всех!";
                Caption(screen, title, size, Color.white);
                return;
            }
            if (incident && incident.Playing)
            {
                incident.Draw();
                return;
            }
            if (abandoned && abandoned.Ending != null)
            {
                abandoned.Ending.Draw();
                return;
            }
            if (service && !changingLayer)
            {
                service.Draw(abandoned);
                if (service.ControlsLocked) return;
            }
            else if (abandoned && !changingLayer) abandoned.DrawHints();
            if (!finished)
            {
                if (changingLayer)
                {
                    float amount = Mathf.Min(curtainTime / CloseTime, (2 * CloseTime + BlackoutTime - curtainTime) / CloseTime);
                    float panelWidth = Mathf.Ceil(Screen.width * .5f) + 1;
                    float edge = panelWidth * Mathf.SmoothStep(0, 1, amount);
                    GUI.DrawTexture(new Rect(edge - panelWidth, 0, panelWidth, Screen.height), innerPark.curtain);
                    GUI.DrawTextureWithTexCoords(new Rect(Screen.width - edge, 0, panelWidth, Screen.height),
                        innerPark.curtain, new Rect(1, 0, -1, 1));
                }
                else if (AtGate)
                {
                    if (layer < 2)
                        DrawKey(innerPark.enterKey, new Vector3(Gate.bounds.center.x, Gate.bounds.max.y + .18f, Gate.bounds.center.z));
                    if (layer > 0)
                        DrawKey(innerPark.returnKey, child.position + new Vector3(.67f, 1.18f, 0));
                }
                return;
            }
            float fade = Fade;
            if (fade <= 0) return;
            label ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset() };
            GUI.depth = -100;
            Matrix4x4 original = GUI.matrix;
            Color originalColor = GUI.color;
            GUI.color = Color.white;

            float scale = Mathf.Min(Screen.width / ViewWidth, Screen.height / ViewHeight);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            Fill(new Rect(0, 0, width, height), new Color(Ink.r, Ink.g, Ink.b, fade));
            if (fade > 0.92f)
            {
                Caption(new Rect(0, height / 2 - 55, width, 64), nextNightTitle, 44, Paper);
                if (OnCompleted == null)
                    Caption(new Rect(0, height / 2 + 20, width, 40), "Enter   ·   Прогуляться ещё раз", 19, Gold);
            }
            GUI.matrix = original;
            GUI.color = originalColor;
        }
    }
}

