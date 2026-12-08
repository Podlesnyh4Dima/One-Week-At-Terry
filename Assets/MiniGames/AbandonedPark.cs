using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using System.Collections;

namespace Terry.MiniGames
{
    public sealed class AbandonedPark : MonoBehaviour
    {
        public Renderer[] clues;
        public Renderer box, console, door, investigator;
        public Transform doorHinge;
        public Shader moonlight;
        public Texture2D fuse;
        public AudioClip pickup, denied, rolling, creak, crows, larryLaugh;
        public Texture2D remains, nightTerry, missingBoard;
        public AudioClip contactNoise, musicBox;
        internal WheelEnding Ending { get; private set; }
        AudioSource feedback, ambience, rollSound;
        float nextAmbientAt;
        AudioClip previousAmbient;
        CustomPassVolume moonlightVolume;
        public bool Delivering { get; private set; }
        static readonly string[] Names = { "Окровавленный ботинок", "Сломанный ключ от игрушки", "Выцветший бантик", "Помятый бубенчик" };
        static readonly int[] Layers = { 0, 1, 1, 2 };
        int collected, target = -1;
        bool exchanged, powered;
        public bool Opened { get; private set; }
        float messageUntil;
        string message;
        Texture icon;
        GUIStyle caption;
        Camera stage;
        Material lightFilter;

        public void StartLighting(Camera camera)
        {
            stage = camera;
            lightFilter = new Material(moonlight);
            moonlightVolume = gameObject.AddComponent<CustomPassVolume>();
            moonlightVolume.targetCamera = stage;
            moonlightVolume.injectionPoint = CustomPassInjectionPoint.AfterPostProcess;
            moonlightVolume.customPasses.Add(new MoonlightPass { name = "Park moonlight", filter = lightFilter });
        }

        public void StartWalk(Camera camera)
        {
            StartLighting(camera);
            feedback = AddSound(.36f);
            ambience = AddSound(.21f);
            rollSound = AddSound(.36f);
            ScheduleAmbient();
        }

        AudioSource AddSound(float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = volume;
            return source;
        }

        void ScheduleAmbient() => nextAmbientAt = Time.unscaledTime + Random.Range(24f, 48f);

        void PlayAmbient()
        {
            AudioClip next;
            do
            {
                int choice = Random.Range(0, collected == clues.Length ? 3 : 2);
                next = choice == 0 ? creak : choice == 1 ? crows : larryLaugh;
            } while (next == previousAmbient);
            previousAmbient = next;
            ambience.panStereo = Random.Range(-.65f, .65f);
            ambience.pitch = next == larryLaugh ? 1f : Random.Range(.94f, 1.04f);
            ambience.PlayOneShot(next);
            ScheduleAmbient();
        }

        sealed class MoonlightPass : CustomPass
        {
            public Material filter;

            protected override void Execute(CustomPassContext ctx)
            {
                // Sample a copy so the shader never reads from its own render target.
                var copy = ctx.customColorBuffer.Value;
                CustomPassUtils.Copy(ctx, ctx.cameraColorBuffer, copy);
                ctx.propertyBlock.SetTexture("_ParkColor", copy.rt);
                CoreUtils.SetRenderTarget(ctx.cmd, ctx.cameraColorBuffer);
                CoreUtils.DrawFullScreen(ctx.cmd, filter, ctx.propertyBlock, 0);
            }
        }

        Renderer ObjectAt(int id)
        {
            if (id < clues.Length) return clues[id];
            if (id == clues.Length) return box;
            return id == clues.Length + 1 ? console : door;
        }

        public void Explore(int layer, float playerX, bool interact)
        {
            float nearest = 1.65f;
            target = -1;
            for (int id = 0; id < clues.Length + 3; id++)
            {
                int level = id < clues.Length ? Layers[id] : id == clues.Length ? 0 : 2;
                Renderer prop = ObjectAt(id);
                if (level != layer || !prop.gameObject.activeInHierarchy) continue;
                float distance = Mathf.Abs(playerX - prop.bounds.center.x);
                if (distance >= nearest) continue;
                target = id;
                nearest = distance;
            }
            if (!interact || target < 0 || Opened || Delivering) return;
            icon = null;
            AudioClip cue = denied;
            if (target < clues.Length)
            {
                Renderer clue = clues[target];
                icon = clue.sharedMaterial.GetTexture("_UnlitColorMap");
                clue.gameObject.SetActive(false);
                collected++;
                cue = pickup;
                message = Names[target] + "  ·  " + collected + "/" + clues.Length;
                target = -1;
            }
            else if (target == clues.Length)
            {
                if (exchanged) message = "Коробка уже приняла вещи.";
                else if (collected < clues.Length) message = $"Нужно собрать все вещи для Ларри. Найдено {collected} из {clues.Length}.";
                else
                {
                    message = "Вещи оставлены в коробке.";
                    cue = pickup;
                    StartCoroutine(DeliverFuse());
                }
            }
            else if (target == clues.Length + 1)
            {
                if (powered) message = "Пульт работает. Можно открыть кабинку.";
                else if (!exchanged) message = "В пульте пустое гнездо. Нужен предохранитель.";
                else
                {
                    powered = true;
                    cue = pickup;
                    message = "Предохранитель установлен. Замок кабинки отключён.";
                }
            }
            else if (!powered) message = "Дверь заперта. Сначала нужно подать питание с пульта.";
            else
            {
                Opened = true;
                Ending = new WheelEnding(this, stage, feedback);
                cue = pickup;
                message = "Дверь кабинки открыта.";
            }
            feedback.clip = cue;
            feedback.Play();
            messageUntil = Time.unscaledTime + 3.2f;
        }

        IEnumerator DeliverFuse()
        {
            Delivering = true;
            // Let the follow camera settle on the exchange before finding its left edge.
            yield return null;
            Bounds hero = investigator.bounds;
            var end = new Vector3(hero.center.x - .28f, hero.min.y + .16f, hero.min.z - .09f);
            float depth = stage.WorldToViewportPoint(end).z;
            float startX = stage.ViewportToWorldPoint(new Vector3(0, .5f, depth)).x - 1f;
            var prop = MakeCard("Rolling fuse", fuse, .56f * fuse.height / fuse.width,
                new Vector3(startX, end.y, end.z)).gameObject;
            rollSound.clip = rolling;
            rollSound.panStereo = -.8f;
            rollSound.Play();
            float elapsed = 0;
            while (elapsed < rolling.length)
            {
                float t = Mathf.Clamp01(elapsed / rolling.length);
                float travel = t * (2 - t);
                prop.transform.position = new Vector3(Mathf.Lerp(startX, end.x, travel),
                    end.y + .08f * Mathf.Abs(Mathf.Sin(travel * 32)) * (1 - travel), end.z);
                prop.transform.rotation = Quaternion.Euler(0, 0, -travel * 900);
                rollSound.panStereo = Mathf.Lerp(-.8f, 0, travel);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            Destroy(prop);
            exchanged = true;
            Delivering = false;
            icon = fuse;
            message = "Получен предохранитель.";
            messageUntil = Time.unscaledTime + 3.2f;
            feedback.clip = pickup;
            feedback.Play();
        }

        internal Renderer MakeCard(string title, Texture2D texture, float height, Vector3 position)
        {
            var prop = new GameObject(title);
            prop.transform.SetParent(transform, false);
            prop.transform.position = position;
            prop.transform.localScale = new Vector3(height * texture.width / texture.height, height, 1);
            prop.AddComponent<MeshFilter>().sharedMesh = box.GetComponent<MeshFilter>().sharedMesh;
            var renderer = prop.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = box.sharedMaterial;
            var paint = new MaterialPropertyBlock();
            paint.SetTexture("_MainTex", texture);
            paint.SetTexture("_UnlitColorMap", texture);
            renderer.SetPropertyBlock(paint);
            return renderer;
        }

        void LateUpdate()
        {
            if (!stage) return;
            if (ambience && !Delivering && !Opened && Time.unscaledTime >= nextAmbientAt) PlayAmbient();
            if (Opened) doorHinge.localRotation = Quaternion.RotateTowards(doorHinge.localRotation,
                Quaternion.Euler(0, 102, 0), 145 * Time.unscaledDeltaTime);
        }

        public void UpdateLamp(float facing)
        {
            if (!stage) return;
            var bounds = investigator.bounds;
            Vector3 lens = bounds.center + new Vector3(facing * bounds.extents.x * .96f, bounds.size.y * .105f, 0);
            lightFilter.SetVector("_Lamp", new Vector4(lens.x, lens.y, lens.z, facing));
            lightFilter.SetVector("_Player", bounds.center);
        }

        public void DrawInteractKey(Bounds b)
        {
            caption ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float unit = Mathf.Min(Screen.width / 1000f, Screen.height / 600f);
            Vector3 p = stage.WorldToScreenPoint(new Vector3(b.center.x, b.max.y + .2f, b.center.z));
            var rect = new Rect(p.x - 16*unit, Screen.height - p.y - 30*unit, 32*unit, 32*unit);
            GUI.Box(rect, GUIContent.none);
            caption.fontSize = Mathf.RoundToInt(24*unit);
            GUI.Label(rect, "E", caption);
        }

        public void DrawHints()
        {
            if (target >= 0 && !Opened && !Delivering) DrawInteractKey(ObjectAt(target).bounds);
            caption ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float unit = Mathf.Min(Screen.width / 1000f, Screen.height / 600f);
            if (Time.unscaledTime >= messageUntil) return;
            var bar = new Rect(Screen.width / 2f - 285*unit, Screen.height - 65*unit, 570*unit, 44*unit);
            GUI.Box(bar, GUIContent.none);
            if (icon)
            {
                GUI.DrawTexture(new Rect(bar.x + 8*unit, bar.y + 4*unit, 42*unit, 36*unit), icon, ScaleMode.ScaleToFit);
                bar.xMin += 50*unit;
            }
            caption.fontSize = Mathf.RoundToInt(17*unit);
            GUI.Label(bar, message, caption);
        }

        void OnDisable()
        {
            if (moonlightVolume)
            {
                moonlightVolume.enabled = false;
                Destroy(moonlightVolume);
            }
            if (lightFilter) Destroy(lightFilter);
        }
    }
}
