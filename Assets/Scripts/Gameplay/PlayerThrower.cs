using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime
{
    public class PlayerThrower : MonoBehaviour
    {
        public GameObject projectilePrefab;
        public Transform throwOrigin;
        public float throwSpeed = 16f;
        public bool ensureMovementScript = true;
        public bool lockTo2p5DPlane = true;
        public float planeZ = 0f;

        [Header("Throw Preview")]
        public bool enableThrowPreview = true;
        public bool allowThrowPreviewToggle = true;
        public KeyCode throwPreviewToggleKey = KeyCode.V;
        public LayerMask previewCollisionMask = ~0;
        [Range(8, 256)] public int previewSteps = 72;
        [Range(0.005f, 0.2f)] public float previewTimeStep = 0.035f;
        public Color previewPathColor = new Color(1f, 0.75f, 0.2f, 0.95f);
        [Min(0.001f)] public float previewLineWidth = 0.05f;
        [Min(0f)] public float previewResumeDelayAfterThrow = 1f;

        private Camera cam;
        private bool throwPreviewVisible = true;
        private LineRenderer previewPathLine;
        private Material previewPathMaterial;
        private readonly List<Vector3> previewPoints = new List<Vector3>(128);

        private GameObject cachedProjectileRef;
        private float cachedExplosionRadius = 1.5f;
        private float cachedExplosionDamage = 0.8f;
        private float cachedProjectileGravityScale = 1f;
        private float cachedProjectileLinearDrag = 0f;
        private float cachedProjectileCastRadius = 0.05f;
        private TriDestructionOrchestrator lastPreviewOrchestrator;
        private int activeTrackedProjectiles;
        private float trackedPreviewSuppressUntil = -1f;
        private float untrackedPreviewSuppressUntil = -1f;

        void Start()
        {
            cam = Camera.main;
            if (!throwOrigin) throwOrigin = transform;

            if (ensureMovementScript)
            {
                var movement = GetComponent<PlayerMovement2D>();
                if (!movement)
                    movement = gameObject.AddComponent<PlayerMovement2D>();

                movement.lockToZPlane = lockTo2p5DPlane;
                movement.planeZ = planeZ;
            }

            throwPreviewVisible = enableThrowPreview;
            CacheProjectilePreviewData();
        }

        void Update()
        {
            if (allowThrowPreviewToggle && Input.GetKeyDown(throwPreviewToggleKey))
                throwPreviewVisible = !throwPreviewVisible;

            if (projectilePrefab != cachedProjectileRef)
                CacheProjectilePreviewData();

            if (enableThrowPreview && throwPreviewVisible && !IsPreviewSuppressedAfterThrow())
                UpdateThrowPreview();
            else
                ClearThrowPreview();

            if (Input.GetMouseButtonDown(1))
                ThrowTowardsMouse();
        }

        void ThrowTowardsMouse()
        {
            if (!projectilePrefab) return;

            Vector3 world = GetMouseWorldPoint();
            Vector3 dir3 = world - throwOrigin.position;
            if (lockTo2p5DPlane)
                dir3.z = 0f;

            if (dir3.sqrMagnitude < 0.0001f)
                return;

            GameObject proj = Instantiate(projectilePrefab, throwOrigin.position, Quaternion.identity);

            var rb2D = proj.GetComponent<Rigidbody2D>();
            if (!rb2D)
            {
                Debug.LogWarning("[PlayerThrower] Projectile prefab requires Rigidbody2D for 2D gameplay.");
                Destroy(proj);
                return;
            }

            Vector2 dir2 = new Vector2(dir3.x, dir3.y).normalized;
            rb2D.velocity = dir2 * throwSpeed;

            float suppressUntil = Time.time + Mathf.Max(0f, previewResumeDelayAfterThrow);
            Projectile projectile = proj.GetComponent<Projectile>();
            if (projectile)
            {
                activeTrackedProjectiles++;
                trackedPreviewSuppressUntil = suppressUntil;
                projectile.onDestroyed += HandleTrackedProjectileDestroyed;
            }
            else
            {
                untrackedPreviewSuppressUntil = suppressUntil;
            }
        }

        void CacheProjectilePreviewData()
        {
            cachedProjectileRef = projectilePrefab;
            cachedExplosionRadius = 1.5f;
            cachedExplosionDamage = 0.8f;
            cachedProjectileGravityScale = 1f;
            cachedProjectileLinearDrag = 0f;
            cachedProjectileCastRadius = 0.05f;

            if (!projectilePrefab)
                return;

            Projectile proj = projectilePrefab.GetComponent<Projectile>();
            if (proj)
            {
                cachedExplosionRadius = Mathf.Max(0.05f, proj.radius);
                cachedExplosionDamage = Mathf.Max(0f, proj.baseDamage);
            }

            Rigidbody2D rb = projectilePrefab.GetComponent<Rigidbody2D>();
            if (rb)
            {
                cachedProjectileGravityScale = rb.gravityScale;
                cachedProjectileLinearDrag = Mathf.Max(0f, rb.drag);
            }

            Collider2D col = projectilePrefab.GetComponent<Collider2D>();
            if (col)
                cachedProjectileCastRadius = EstimateColliderRadius(col);
        }

        static float EstimateColliderRadius(Collider2D col)
        {
            if (!col)
                return 0.05f;

            Vector3 ls = col.transform.localScale;
            float sx = Mathf.Abs(ls.x);
            float sy = Mathf.Abs(ls.y);
            float scaleMax = Mathf.Max(sx, sy);

            if (col is CircleCollider2D cc)
                return Mathf.Max(0.01f, cc.radius * scaleMax);
            if (col is CapsuleCollider2D cap)
                return Mathf.Max(0.01f, Mathf.Min(cap.size.x * sx, cap.size.y * sy) * 0.5f);
            if (col is BoxCollider2D box)
                return Mathf.Max(0.01f, Mathf.Min(box.size.x * sx, box.size.y * sy) * 0.5f);

            return 0.05f;
        }

        void UpdateThrowPreview()
        {
            if (!projectilePrefab || !throwOrigin)
            {
                ClearThrowPreview();
                return;
            }

            Vector3 world = GetMouseWorldPoint();
            Vector3 dir3 = world - throwOrigin.position;
            if (lockTo2p5DPlane)
                dir3.z = 0f;
            if (dir3.sqrMagnitude < 0.0001f)
            {
                ClearThrowPreview();
                return;
            }

            Vector2 origin = new Vector2(throwOrigin.position.x, throwOrigin.position.y);
            Vector2 velocity = new Vector2(dir3.x, dir3.y).normalized * throwSpeed;
            Vector2 gravity = Physics2D.gravity * cachedProjectileGravityScale;
            float dt = Mathf.Max(0.005f, previewTimeStep);
            int steps = Mathf.Max(8, previewSteps);

            previewPoints.Clear();
            previewPoints.Add(new Vector3(origin.x, origin.y, planeZ));

            Vector2 prevPos = origin;
            Vector2 simPos = origin;
            Vector2 simVel = velocity;
            bool hitFound = false;
            Vector2 hitPoint = Vector2.zero;
            TriDestructionOrchestrator hitOrchestrator = null;

            for (int i = 0; i < steps; i++)
            {
                simVel += gravity * dt;
                float dragFactor = 1f / (1f + cachedProjectileLinearDrag * dt);
                simVel *= dragFactor;
                Vector2 nextPos = simPos + simVel * dt;

                if (TrySegmentHit(prevPos, nextPos, out Vector2 segmentHit, out TriDestructionOrchestrator segmentOrchestrator))
                {
                    hitFound = true;
                    hitPoint = segmentHit;
                    hitOrchestrator = segmentOrchestrator;
                    previewPoints.Add(new Vector3(segmentHit.x, segmentHit.y, planeZ));
                    break;
                }

                previewPoints.Add(new Vector3(nextPos.x, nextPos.y, planeZ));
                prevPos = nextPos;
                simPos = nextPos;
            }

            EnsurePreviewPathRenderer();
            if (previewPathLine && previewPoints.Count >= 2)
            {
                previewPathLine.enabled = true;
                previewPathLine.startWidth = previewLineWidth;
                previewPathLine.endWidth = previewLineWidth;
                previewPathLine.startColor = previewPathColor;
                previewPathLine.endColor = previewPathColor;
                previewPathLine.positionCount = previewPoints.Count;
                for (int i = 0; i < previewPoints.Count; i++)
                    previewPathLine.SetPosition(i, previewPoints[i]);
            }
            else if (previewPathLine)
            {
                previewPathLine.enabled = false;
            }

            if (!hitFound || !hitOrchestrator)
            {
                if (lastPreviewOrchestrator)
                    lastPreviewOrchestrator.ClearExplosionPreview();
                lastPreviewOrchestrator = null;
                return;
            }

            if (lastPreviewOrchestrator && lastPreviewOrchestrator != hitOrchestrator)
                lastPreviewOrchestrator.ClearExplosionPreview();

            hitOrchestrator.SetExplosionPreview(
                new Vector3(hitPoint.x, hitPoint.y, planeZ),
                cachedExplosionRadius,
                cachedExplosionDamage);
            lastPreviewOrchestrator = hitOrchestrator;
        }

        bool TrySegmentHit(Vector2 from, Vector2 to, out Vector2 hitPoint, out TriDestructionOrchestrator hitOrchestrator)
        {
            hitPoint = Vector2.zero;
            hitOrchestrator = null;
            Vector2 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.0001f)
                return false;

            Vector2 dir = delta / dist;
            RaycastHit2D hit;
            if (cachedProjectileCastRadius > 0.001f)
                hit = Physics2D.CircleCast(from, cachedProjectileCastRadius, dir, dist, previewCollisionMask);
            else
                hit = Physics2D.Linecast(from, to, previewCollisionMask);

            if (!hit.collider)
                return false;
            if (hit.collider.transform.IsChildOf(transform))
                return false;

            hitOrchestrator = hit.collider.GetComponentInParent<TriDestructionOrchestrator>();
            if (!hitOrchestrator)
                return false;

            hitPoint = hit.point;
            return true;
        }

        void ClearThrowPreview()
        {
            if (previewPathLine)
                previewPathLine.enabled = false;
            if (lastPreviewOrchestrator)
                lastPreviewOrchestrator.ClearExplosionPreview();
            lastPreviewOrchestrator = null;
        }

        void OnDestroy()
        {
            if (previewPathMaterial)
                Destroy(previewPathMaterial);
            ClearThrowPreview();
        }

        void HandleTrackedProjectileDestroyed(Projectile projectile)
        {
            activeTrackedProjectiles = Mathf.Max(0, activeTrackedProjectiles - 1);
        }

        bool IsPreviewSuppressedAfterThrow()
        {
            bool trackedSuppressed = activeTrackedProjectiles > 0 && Time.time < trackedPreviewSuppressUntil;
            bool untrackedSuppressed = Time.time < untrackedPreviewSuppressUntil;
            return trackedSuppressed || untrackedSuppressed;
        }

        void EnsurePreviewPathRenderer()
        {
            if (previewPathLine)
                return;

            Transform child = transform.Find("ThrowPreviewPath");
            GameObject go;
            if (child)
            {
                go = child.gameObject;
            }
            else
            {
                go = new GameObject("ThrowPreviewPath");
                go.transform.SetParent(transform, false);
            }

            previewPathLine = go.GetComponent<LineRenderer>();
            if (!previewPathLine)
                previewPathLine = go.AddComponent<LineRenderer>();

            Shader shader = Shader.Find("Sprites/Default");
            if (!shader)
                shader = Shader.Find("Unlit/Color");
            if (shader && !previewPathMaterial)
                previewPathMaterial = new Material(shader);
            if (previewPathMaterial)
                previewPathLine.material = previewPathMaterial;

            previewPathLine.useWorldSpace = true;
            previewPathLine.loop = false;
            previewPathLine.positionCount = 0;
            previewPathLine.numCornerVertices = 2;
            previewPathLine.numCapVertices = 2;
            previewPathLine.sortingOrder = 5000;
            previewPathLine.enabled = false;
        }

        Vector3 GetMouseWorldPoint()
        {
            if (!cam)
                return throwOrigin.position + Vector3.right;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Mathf.Abs(ray.direction.z) > 0.0001f)
            {
                float t = (planeZ - ray.origin.z) / ray.direction.z;
                if (t >= 0f)
                {
                    Vector3 worldOnPlane = ray.origin + ray.direction * t;
                    worldOnPlane.z = planeZ;
                    return worldOnPlane;
                }
            }

            float camDist = Mathf.Abs(cam.transform.position.z - planeZ);
            Vector3 fallback = cam.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, camDist));
            fallback.z = planeZ;
            return fallback;
        }
    }


}