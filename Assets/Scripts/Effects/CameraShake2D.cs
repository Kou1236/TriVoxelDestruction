using UnityEngine;

namespace TriVoxel.Runtime
{
    public class CameraShake2D : MonoBehaviour
    {
        public static CameraShake2D Instance { get; private set; }

        private float timer;
        private float duration;
        private float amplitude;
        private float frequency;
        private Vector3 previousOffset;

        void Awake()
        {
            if (Instance && Instance != this)
                return;

            Instance = this;
        }

        void LateUpdate()
        {
            if (previousOffset != Vector3.zero)
            {
                transform.position -= previousOffset;
                previousOffset = Vector3.zero;
            }

            if (timer <= 0f || amplitude <= 0f || duration <= 0f)
                return;

            timer -= Time.deltaTime;
            float normalized = Mathf.Clamp01(timer / duration);
            float damper = normalized * normalized;
            float t = Time.time * Mathf.Max(1f, frequency);
            float x = (Mathf.PerlinNoise(t, 0.19f) - 0.5f) * 2f;
            float y = (Mathf.PerlinNoise(0.73f, t) - 0.5f) * 2f;
            previousOffset = new Vector3(x, y, 0f) * (amplitude * damper);
            transform.position += previousOffset;

            if (timer <= 0f)
            {
                timer = 0f;
                duration = 0f;
                amplitude = 0f;
                frequency = 0f;
            }
        }

        void OnDisable()
        {
            if (previousOffset != Vector3.zero)
            {
                transform.position -= previousOffset;
                previousOffset = Vector3.zero;
            }

            timer = 0f;
            duration = 0f;
            amplitude = 0f;
            frequency = 0f;
        }

        public void Shake(float shakeAmplitude, float shakeDuration, float shakeFrequency = 30f)
        {
            float a = Mathf.Max(0f, shakeAmplitude);
            float d = Mathf.Max(0f, shakeDuration);
            if (a <= 0f || d <= 0f)
                return;

            amplitude = Mathf.Max(amplitude, a);
            duration = Mathf.Max(duration, d);
            timer = duration;
            frequency = Mathf.Max(frequency, Mathf.Max(1f, shakeFrequency));
        }

        public static void ShakeMain(float shakeAmplitude, float shakeDuration, float shakeFrequency = 30f)
        {
            CameraShake2D shaker = Instance;
            if (!shaker)
            {
                Camera cam = Camera.main;
                if (!cam)
                    return;

                shaker = cam.GetComponent<CameraShake2D>();
                if (!shaker)
                    shaker = cam.gameObject.AddComponent<CameraShake2D>();
            }

            shaker.Shake(shakeAmplitude, shakeDuration, shakeFrequency);
        }
    }
}