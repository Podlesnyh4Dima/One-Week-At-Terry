using UnityEngine;

namespace Terry.MiniGames
{
    public sealed class RidePark : MonoBehaviour
    {
        public Renderer wheelMeadow, rink, elephantStage, arch;
        public AudioClip wheelChime, brassCall;
        [SerializeField] Transform wheel;
        [SerializeField] Transform[] cabins, cars;
        [SerializeField, Min(0)] float degreesPerSecond = 11;
        Vector3[] carStarts;
        Quaternion wheelRest;

        void Awake()
        {
            carStarts = System.Array.ConvertAll(cars, car => car.localPosition);
            wheelRest = wheel.localRotation;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            Quaternion turn = Quaternion.AngleAxis(Mathf.Repeat(t * degreesPerSecond, 360), Vector3.forward);
            wheel.localRotation = wheelRest * turn;
            foreach (Transform cabin in cabins)
                cabin.localRotation = Quaternion.Inverse(turn);

            for (int i = 0; i < cars.Length; i++)
            {
                float phase = t * (.64f + .07f * i) + i * 2.1f;
                float horizontal = Mathf.Sin(phase);
                cars[i].localPosition = carStarts[i] + new Vector3(horizontal * (2.35f + .22f * i),
                    .10f * Mathf.Cos(phase), 0);
                // The teal car is painted facing left. Turn each cutout at the end of its run.
                float facing = Mathf.Clamp(Mathf.Cos(phase) * 5, -1, 1) * (i == 1 ? -1 : 1);
                cars[i].localRotation = Quaternion.Euler(0, 90 * (1 - facing), 3 * horizontal);
            }
        }
    }
}

