using System.Collections.Generic;
using TriVoxel.Runtime.Application.Support;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public sealed class TriSupportCollider2DService
    {
        readonly TriSupportColliderRuntimeSystem runtimeSystem = new TriSupportColliderRuntimeSystem();

        public bool HasPendingDirtyTriangles => runtimeSystem.HasPendingDirtyTriangles;

        public void ApplySettings(TriSupportCollider2DSettings value)
        {
            runtimeSystem.ApplySettings(value);
        }

        public void MarkTriangleDirty(int triangleId)
        {
            runtimeSystem.MarkTriangleDirty(triangleId);
        }

        public void Rebuild(Transform owner, TriangleCell[] cells, Vector3[] verts)
        {
            runtimeSystem.Rebuild(owner, cells, verts);
        }

        public void ForceFullRebuildImmediate(Transform owner, TriangleCell[] cells, Vector3[] verts, bool forceSyncNow = true)
        {
            runtimeSystem.ForceFullRebuildImmediate(owner, cells, verts, forceSyncNow);
        }

        public void ClearImmediate()
        {
            runtimeSystem.ClearImmediate();
        }

        public void CollapseDirtyTrianglesImmediate()
        {
            runtimeSystem.CollapseDirtyTrianglesImmediate();
        }

        public int RemoveTrianglesImmediate(IReadOnlyList<int> triangleIds, bool forceSyncNow = true)
        {
            return runtimeSystem.RemoveTrianglesImmediate(triangleIds, forceSyncNow);
        }

        public void FlushPendingSyncIfDue()
        {
            runtimeSystem.FlushPendingSyncIfDue();
        }
    }
}
