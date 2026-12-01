using UnityEngine;

namespace Terry.MiniGames
{
    public sealed class InnerPark : MonoBehaviour
    {
        public Renderer aviary, foodCourt, moonStage, arch;
        public Texture2D enterKey, returnKey, curtain;
        public AudioClip curtainSlide, birdDuet, magicMarch;
        [SerializeField] Transform parrot, falcon, rabbit, wolf;
        Vector3 parrotStart, falconStart, rabbitStart;

        void Awake()
        {
            parrotStart = parrot.localPosition;
            falconStart = falcon.localPosition;
            rabbitStart = rabbit.localPosition;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            // Kesha hops on the perch as Savely sweeps through the hoop.
            float hop = Mathf.Max(0, Mathf.Sin(t * 3.8f));
            parrot.localPosition = parrotStart + Vector3.up * (.23f * hop);
            parrot.localRotation = Quaternion.Euler(0, 0, 7f * Mathf.Sin(t * 3.8f));
            float flight = t * 1.55f;
            falcon.localPosition = falconStart + new Vector3(.95f * Mathf.Sin(flight), .38f * Mathf.Cos(flight), .12f * Mathf.Cos(flight));
            falcon.localRotation = Quaternion.Euler(0, 0, 15f * Mathf.Cos(flight));

            // Umi rises from the hat on Klyk's downbeat.
            float beat = Mathf.Sin(t * 2.4f);
            float reveal = Mathf.SmoothStep(0, 1, (beat + 1) / 2);
            rabbit.localPosition = rabbitStart + Vector3.up * (.74f * reveal);
            rabbit.localScale = new Vector3(1, .54f + .46f * reveal, 1);
            wolf.localRotation = Quaternion.Euler(0, 0, 5.5f * beat);
        }
    }
}
