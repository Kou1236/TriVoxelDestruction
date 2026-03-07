using UnityEngine;
using System;

namespace TriVoxel.Runtime
{
    public class Projectile : MonoBehaviour
    {
        public float baseDamage = 0.8f;
        public float radius = 1.5f;
        public Action<Projectile> onDestroyed;
        private bool exploded;

        void TriggerExplosion(TriDestructionOrchestrator hitOrchestrator, Vector3 hitPoint)
        {
            if (exploded)
                return;

            exploded = true;
            if (hitOrchestrator != null)
                hitOrchestrator.ApplyExplosionAtPoint(hitPoint, radius, baseDamage);

            Destroy(gameObject);
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            var hitOrchestrator = collision.collider.GetComponentInParent<TriDestructionOrchestrator>();
            Vector2 p = collision.contactCount > 0 ? collision.GetContact(0).point : (Vector2)transform.position;
            TriggerExplosion(hitOrchestrator, new Vector3(p.x, p.y, 0f));
        }

        void OnDestroy()
        {
            onDestroyed?.Invoke(this);
            onDestroyed = null;
        }
    }

}