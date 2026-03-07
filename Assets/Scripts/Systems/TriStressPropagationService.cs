using System;
using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public sealed class TriStressPropagationService
    {
        struct PendingStressHit
        {
            public int triangleId;
            public float damage;
            public float executeAt;
        }

        struct StressNode
        {
            public int triangleId;
            public int depth;
            public float damage;
        }

        struct StressSource
        {
            public int triangleId;
            public float damage;
        }

        public bool useStressPropagation = true;
        public int stressSourceCount = 3;
        public int stressMaxHops = 10;
        public float stressFalloffPerHop = 0.72f;
        public float stressDelayPerHop = 0.05f;
        public float stressMinDamage = 0.03f;
        public int stressMaxQueuedHits = 20000;
        public int stressApplyBudgetPerFrame = 256;
        public Func<int, float> getTriangleDamageMultiplier;
        public Func<int, float> getTriangleStressConductivity;
        public Func<int, bool> isTriangleExplosionDestructible;

        private readonly List<PendingStressHit> pendingStressHitHeap = new List<PendingStressHit>(1024);
        private readonly List<StressSource> sourceBuffer = new List<StressSource>(64);
        private readonly List<int> sourceCandidateBuffer = new List<int>(512);
        private readonly Queue<StressNode> bfsQueue = new Queue<StressNode>(512);
        private int[] visitMarks;
        private int visitToken = 1;
        private float[] accumulatedDamageValues;
        private int[] accumulatedDamageMarks;
        private int accumulatedDamageToken = 1;

        public int PendingHitCount => pendingStressHitHeap.Count;

        public bool QueueExplosion(
            TriangleCell[] cells,
            Vector3[] verts,
            Vector2 localPos,
            float radius,
            float baseDamage,
            float now,
            Func<int, int, bool> hasIntactEdgeBetween,
            TriTriangleSpatialHash2D spatialHash = null)
        {
            if (!useStressPropagation || cells == null || verts == null)
                return false;

            if (CollectStressSources(cells, verts, localPos, radius, baseDamage, spatialHash) <= 0)
                return false;

            int desiredCount = Mathf.Min(Mathf.Max(1, stressSourceCount), sourceBuffer.Count);

            for (int i = 0; i < desiredCount; i++)
            {
                StressSource src = sourceBuffer[i];
                QueueStressWaveFromTriangle(
                    src.triangleId,
                    src.damage,
                    now,
                    cells,
                    hasIntactEdgeBetween);
            }

            return true;
        }

        public void BuildPredictedExplosionTriangles(
            TriangleCell[] cells,
            Vector3[] verts,
            Vector2 localPos,
            float radius,
            float baseDamage,
            Func<int, int, bool> hasIntactEdgeBetween,
            List<int> results,
            TriTriangleSpatialHash2D spatialHash = null)
        {
            if (results == null)
                return;

            results.Clear();
            s_predictedDamageScratch.Clear();
            BuildPredictedExplosionDamage(
                cells,
                verts,
                localPos,
                radius,
                baseDamage,
                hasIntactEdgeBetween,
                results,
                s_predictedDamageScratch,
                spatialHash);
        }

        private static readonly List<float> s_predictedDamageScratch = new List<float>(256);

        public void BuildPredictedExplosionDamage(
            TriangleCell[] cells,
            Vector3[] verts,
            Vector2 localPos,
            float radius,
            float baseDamage,
            Func<int, int, bool> hasIntactEdgeBetween,
            List<int> results,
            List<float> damages,
            TriTriangleSpatialHash2D spatialHash = null)
        {
            if (results == null || damages == null)
                return;

            results.Clear();
            damages.Clear();
            if (cells == null || verts == null)
                return;

            if (!useStressPropagation)
            {
                float safeRadius = Mathf.Max(0.0001f, radius);
                if (spatialHash != null)
                {
                    sourceCandidateBuffer.Clear();
                    spatialHash.QueryCircle(localPos, safeRadius, sourceCandidateBuffer);
                    for (int i = 0; i < sourceCandidateBuffer.Count; i++)
                        TryCollectNonStressHit(sourceCandidateBuffer[i]);
                }
                else
                {
                    for (int i = 0; i < cells.Length; i++)
                        TryCollectNonStressHit(i);
                }

                return;

                void TryCollectNonStressHit(int triId)
                {
                    if (triId < 0 || triId >= cells.Length)
                        return;

                    TriangleCell c = cells[triId];
                    if (!c.alive)
                        return;
                    if (!ResolveExplosionDestructible(triId))
                        return;

                    Vector2 a = new Vector2(verts[c.v0].x, verts[c.v0].y);
                    Vector2 b = new Vector2(verts[c.v1].x, verts[c.v1].y);
                    Vector2 d = new Vector2(verts[c.v2].x, verts[c.v2].y);
                    float dist = TriGeometry2DUtil.ExplosionDistanceHybrid(localPos, a, b, d);
                    if (dist > safeRadius)
                        return;

                    float damage = baseDamage * (1f - dist / safeRadius) * ResolveDamageMultiplier(triId);
                    if (damage <= 0f)
                        return;

                    results.Add(triId);
                    damages.Add(damage);
                }
            }

            if (CollectStressSources(cells, verts, localPos, radius, baseDamage, spatialHash) <= 0)
                return;

            EnsureAccumulatedDamageArrays(cells.Length);
            int damageToken = NextAccumulatedDamageToken();
            int desiredCount = Mathf.Min(Mathf.Max(1, stressSourceCount), sourceBuffer.Count);
            for (int i = 0; i < desiredCount; i++)
            {
                StressSource src = sourceBuffer[i];
                CollectStressWaveDamage(
                    src.triangleId,
                    src.damage,
                    cells,
                    hasIntactEdgeBetween,
                    damageToken);
            }

            for (int i = 0; i < cells.Length; i++)
            {
                if (accumulatedDamageMarks[i] != damageToken)
                    continue;
                float damage = accumulatedDamageValues[i];
                if (damage <= 0f)
                    continue;

                results.Add(i);
                damages.Add(damage);
            }
        }

        public bool ProcessPending(float now, TriangleCell[] cells, Func<int, float, bool> applyDamage)
        {
            if (pendingStressHitHeap.Count == 0 || cells == null || applyDamage == null)
                return false;

            int budget = Mathf.Max(1, stressApplyBudgetPerFrame);
            int applied = 0;
            bool anyApplied = false;

            while (pendingStressHitHeap.Count > 0 && applied < budget)
            {
                PendingStressHit next = pendingStressHitHeap[0];
                if (next.executeAt > now)
                    break;

                PendingStressHit hit = PopMinPendingHit();
                if (applyDamage(hit.triangleId, hit.damage))
                    anyApplied = true;
                applied++;
            }

            return anyApplied;
        }

        void QueueStressWaveFromTriangle(
            int sourceTriangleId,
            float sourceDamage,
            float now,
            TriangleCell[] cells,
            Func<int, int, bool> hasIntactEdgeBetween)
        {
            if (sourceTriangleId < 0 || sourceTriangleId >= cells.Length || sourceDamage <= 0f)
                return;
            if (!ResolveExplosionDestructible(sourceTriangleId))
                return;

            EnsureVisitMarks(cells.Length);
            int token = NextVisitToken();

            bfsQueue.Clear();
            visitMarks[sourceTriangleId] = token;
            bfsQueue.Enqueue(new StressNode
            {
                triangleId = sourceTriangleId,
                depth = 0,
                damage = sourceDamage
            });

            while (bfsQueue.Count > 0)
            {
                StressNode node = bfsQueue.Dequeue();
                float propagatedDamage = node.damage;
                if (propagatedDamage < stressMinDamage)
                    continue;

                ScheduleStressHit(node.triangleId, propagatedDamage, node.depth, now, cells.Length);

                if (node.depth >= stressMaxHops)
                    continue;

                foreach (int nei in cells[node.triangleId].neighbors)
                {
                    if (nei < 0 || nei >= cells.Length)
                        continue;
                    if (visitMarks[nei] == token || !cells[nei].alive)
                        continue;
                    if (hasIntactEdgeBetween != null && !hasIntactEdgeBetween(node.triangleId, nei))
                        continue;
                    if (!ResolveExplosionDestructible(nei))
                        continue;

                    float nextDamage = propagatedDamage * stressFalloffPerHop * ResolveStressConductivity(nei);
                    if (nextDamage < stressMinDamage)
                        continue;

                    visitMarks[nei] = token;
                    bfsQueue.Enqueue(new StressNode
                    {
                        triangleId = nei,
                        depth = node.depth + 1,
                        damage = nextDamage
                    });
                }
            }
        }

        void CollectStressWaveDamage(
            int sourceTriangleId,
            float sourceDamage,
            TriangleCell[] cells,
            Func<int, int, bool> hasIntactEdgeBetween,
            int damageToken)
        {
            if (sourceTriangleId < 0 || sourceTriangleId >= cells.Length || sourceDamage <= 0f)
                return;
            if (!ResolveExplosionDestructible(sourceTriangleId))
                return;

            EnsureVisitMarks(cells.Length);
            int token = NextVisitToken();

            bfsQueue.Clear();
            visitMarks[sourceTriangleId] = token;
            bfsQueue.Enqueue(new StressNode
            {
                triangleId = sourceTriangleId,
                depth = 0,
                damage = sourceDamage
            });

            while (bfsQueue.Count > 0)
            {
                StressNode node = bfsQueue.Dequeue();
                float propagatedDamage = node.damage;
                if (propagatedDamage < stressMinDamage)
                    continue;

                if (accumulatedDamageMarks[node.triangleId] != damageToken)
                {
                    accumulatedDamageMarks[node.triangleId] = damageToken;
                    accumulatedDamageValues[node.triangleId] = propagatedDamage;
                }
                else
                {
                    accumulatedDamageValues[node.triangleId] += propagatedDamage;
                }

                if (node.depth >= stressMaxHops)
                    continue;

                foreach (int nei in cells[node.triangleId].neighbors)
                {
                    if (nei < 0 || nei >= cells.Length)
                        continue;
                    if (visitMarks[nei] == token || !cells[nei].alive)
                        continue;
                    if (hasIntactEdgeBetween != null && !hasIntactEdgeBetween(node.triangleId, nei))
                        continue;
                    if (!ResolveExplosionDestructible(nei))
                        continue;

                    float nextDamage = propagatedDamage * stressFalloffPerHop * ResolveStressConductivity(nei);
                    if (nextDamage < stressMinDamage)
                        continue;

                    visitMarks[nei] = token;
                    bfsQueue.Enqueue(new StressNode
                    {
                        triangleId = nei,
                        depth = node.depth + 1,
                        damage = nextDamage
                    });
                }
            }
        }

        int CollectStressSources(
            TriangleCell[] cells,
            Vector3[] verts,
            Vector2 localPos,
            float radius,
            float baseDamage,
            TriTriangleSpatialHash2D spatialHash)
        {
            float safeRadius = Mathf.Max(0.0001f, radius);
            sourceBuffer.Clear();
            if (spatialHash != null)
            {
                sourceCandidateBuffer.Clear();
                spatialHash.QueryCircle(localPos, safeRadius, sourceCandidateBuffer);
                for (int i = 0; i < sourceCandidateBuffer.Count; i++)
                    TryAddSource(sourceCandidateBuffer[i]);
            }
            else
            {
                for (int i = 0; i < cells.Length; i++)
                    TryAddSource(i);
            }

            if (sourceBuffer.Count == 0)
                return 0;

            sourceBuffer.Sort((x, y) => y.damage.CompareTo(x.damage));
            return sourceBuffer.Count;

            void TryAddSource(int triId)
            {
                if (triId < 0 || triId >= cells.Length)
                    return;

                TriangleCell c = cells[triId];
                if (!c.alive)
                    return;
                if (!ResolveExplosionDestructible(triId))
                    return;

                Vector2 a = new Vector2(verts[c.v0].x, verts[c.v0].y);
                Vector2 b = new Vector2(verts[c.v1].x, verts[c.v1].y);
                Vector2 d = new Vector2(verts[c.v2].x, verts[c.v2].y);
                float dist = TriGeometry2DUtil.DistancePointToTriangle(localPos, a, b, d);
                if (dist > safeRadius)
                    return;

                float damage = baseDamage * (1f - dist / safeRadius) * ResolveDamageMultiplier(triId);
                if (damage < stressMinDamage)
                    return;

                sourceBuffer.Add(new StressSource
                {
                    triangleId = triId,
                    damage = damage
                });
            }
        }

        void ScheduleStressHit(int triangleId, float damage, int depth, float now, int cellCount)
        {
            if (pendingStressHitHeap.Count >= stressMaxQueuedHits)
                return;
            if (triangleId < 0 || triangleId >= cellCount || damage <= 0f)
                return;

            PushPendingHit(new PendingStressHit
            {
                triangleId = triangleId,
                damage = damage,
                executeAt = now + depth * stressDelayPerHop
            });
        }

        void EnsureVisitMarks(int size)
        {
            if (visitMarks == null || visitMarks.Length != size)
            {
                visitMarks = new int[size];
                visitToken = 1;
            }
        }

        void EnsureAccumulatedDamageArrays(int size)
        {
            if (accumulatedDamageValues == null || accumulatedDamageValues.Length != size)
            {
                accumulatedDamageValues = new float[size];
                accumulatedDamageMarks = new int[size];
                accumulatedDamageToken = 1;
                return;
            }

            if (accumulatedDamageMarks == null || accumulatedDamageMarks.Length != size)
            {
                accumulatedDamageMarks = new int[size];
                accumulatedDamageToken = 1;
            }
        }

        int NextVisitToken()
        {
            if (visitMarks == null || visitMarks.Length == 0)
                return 1;

            if (visitToken == int.MaxValue)
            {
                Array.Clear(visitMarks, 0, visitMarks.Length);
                visitToken = 1;
            }
            else
            {
                visitToken++;
            }

            return visitToken;
        }

        int NextAccumulatedDamageToken()
        {
            if (accumulatedDamageMarks == null || accumulatedDamageMarks.Length == 0)
                return 1;

            if (accumulatedDamageToken == int.MaxValue)
            {
                Array.Clear(accumulatedDamageMarks, 0, accumulatedDamageMarks.Length);
                Array.Clear(accumulatedDamageValues, 0, accumulatedDamageValues.Length);
                accumulatedDamageToken = 1;
            }
            else
            {
                accumulatedDamageToken++;
            }

            return accumulatedDamageToken;
        }

        float ResolveDamageMultiplier(int triangleId)
        {
            if (getTriangleDamageMultiplier == null)
                return 1f;

            return Mathf.Max(0f, getTriangleDamageMultiplier(triangleId));
        }

        float ResolveStressConductivity(int triangleId)
        {
            if (getTriangleStressConductivity == null)
                return 1f;

            return Mathf.Max(0f, getTriangleStressConductivity(triangleId));
        }

        bool ResolveExplosionDestructible(int triangleId)
        {
            if (isTriangleExplosionDestructible == null)
                return true;

            return isTriangleExplosionDestructible(triangleId);
        }

        void PushPendingHit(PendingStressHit hit)
        {
            pendingStressHitHeap.Add(hit);
            SiftUpPendingHit(pendingStressHitHeap.Count - 1);
        }

        PendingStressHit PopMinPendingHit()
        {
            int lastIndex = pendingStressHitHeap.Count - 1;
            PendingStressHit min = pendingStressHitHeap[0];
            PendingStressHit last = pendingStressHitHeap[lastIndex];
            pendingStressHitHeap.RemoveAt(lastIndex);

            if (pendingStressHitHeap.Count > 0)
            {
                pendingStressHitHeap[0] = last;
                SiftDownPendingHit(0);
            }

            return min;
        }

        void SiftUpPendingHit(int index)
        {
            while (index > 0)
            {
                int parent = (index - 1) >> 1;
                if (pendingStressHitHeap[parent].executeAt <= pendingStressHitHeap[index].executeAt)
                    break;

                PendingStressHit tmp = pendingStressHitHeap[parent];
                pendingStressHitHeap[parent] = pendingStressHitHeap[index];
                pendingStressHitHeap[index] = tmp;
                index = parent;
            }
        }

        void SiftDownPendingHit(int index)
        {
            int count = pendingStressHitHeap.Count;
            while (true)
            {
                int left = index * 2 + 1;
                if (left >= count)
                    break;

                int right = left + 1;
                int smallest = left;
                if (right < count && pendingStressHitHeap[right].executeAt < pendingStressHitHeap[left].executeAt)
                    smallest = right;

                if (pendingStressHitHeap[index].executeAt <= pendingStressHitHeap[smallest].executeAt)
                    break;

                PendingStressHit tmp = pendingStressHitHeap[index];
                pendingStressHitHeap[index] = pendingStressHitHeap[smallest];
                pendingStressHitHeap[smallest] = tmp;
                index = smallest;
            }
        }
    }
}