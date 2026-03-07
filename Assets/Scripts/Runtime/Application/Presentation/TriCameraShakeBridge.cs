using TriVoxel.Runtime.Application.Config;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Presentation
{
    public static class TriCameraShakeBridge
    {
        public static void TriggerDig(TriCameraShakeSettings settings)
        {
            if (!settings.EnableCameraShake)
                return;
            if (settings.DigShakeAmplitude <= 0f || settings.DigShakeDuration <= 0f)
                return;

            CameraShake2D.ShakeMain(
                settings.DigShakeAmplitude,
                settings.DigShakeDuration,
                Mathf.Max(1f, settings.CameraShakeFrequency));
        }

        public static void TriggerExplosion(TriCameraShakeSettings settings, float radius, float totalDamage)
        {
            if (!settings.EnableCameraShake)
                return;
            if (settings.ExplosionShakeDuration <= 0f)
                return;

            float amplitude = settings.ExplosionShakeBaseAmplitude +
                              Mathf.Max(0f, radius) * settings.ExplosionShakeRadiusFactor +
                              Mathf.Max(0f, totalDamage) * settings.ExplosionShakeDamageFactor;
            amplitude = Mathf.Min(amplitude, Mathf.Max(0f, settings.ExplosionShakeMaxAmplitude));
            if (amplitude <= 0f)
                return;

            CameraShake2D.ShakeMain(
                amplitude,
                settings.ExplosionShakeDuration,
                Mathf.Max(1f, settings.CameraShakeFrequency));
        }
    }
}
