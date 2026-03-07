using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriFrameBudgetScheduler
    {
        static int frameCount = -1;
        static float spentMs;

        static void EnsureFrame()
        {
            if (frameCount == Time.frameCount)
                return;

            frameCount = Time.frameCount;
            spentMs = 0f;
        }

        public static bool HasBudget(float budgetMs, float estimatedCostMs)
        {
            EnsureFrame();
            float safeBudget = Mathf.Max(0f, budgetMs);
            float safeEstimate = Mathf.Max(0f, estimatedCostMs);
            return spentMs + safeEstimate <= safeBudget;
        }

        public static void ReportActual(float elapsedMs)
        {
            EnsureFrame();
            spentMs += Mathf.Max(0f, elapsedMs);
        }

        public static float GetSpentMs()
        {
            EnsureFrame();
            return spentMs;
        }
    }
}