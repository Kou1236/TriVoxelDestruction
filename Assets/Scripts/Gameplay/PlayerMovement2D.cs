using System.Text;
using UnityEngine;

namespace TriVoxel.Runtime
{
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class PlayerMovement2D : MonoBehaviour
    {
        [Header("Move")]
        public string horizontalAxis = "Horizontal";
        public float moveSpeed = 6f;
        public float moveAcceleration = 45f;
        [Range(0f, 1f)] public float airControlPercent = 0.6f;

        [Header("Jump")]
        public KeyCode jumpKey = KeyCode.Space;
        public float jumpVelocity = 8f;
        [Min(0f)] public float coyoteTime = 0.12f;
        [Min(0f)] public float jumpBufferTime = 0.12f;
        [Min(0f)] public float jumpHoldTime = 0.14f;
        [Min(0f)] public float jumpHoldAcceleration = 26f;
        [Range(0.05f, 1f)] public float jumpCutMultiplier = 0.55f;
        public float groundedCheckDistance = 0.08f;
        public float minGroundNormalY = 0.45f;
        public float groundedStickVelocity = 1.5f;
        [Min(0f)] public float groundedStickGraceTime = 0.06f;
        [Min(0f)] public float extraGroundProbeDistance = 0.06f;

        [Header("Ground Layer")]
        public LayerMask groundMask = ~0;
        public bool autoUseSupportLayerAsGroundMask = true;
        public string supportLayerName = "PlayerSupport";
        [Range(0, 31)] public int supportLayerFallback = 9;

        [Header("Ground Stabilization")]
        [Min(0f)] public float transientSupportGroundGraceTime = 0.08f;
        [Range(0f, 1f)] public float transientSupportMinNormalY = 0.2f;
        [Min(0f)] public float transientSupportExtraCastDistance = 0.03f;

        [Header("2.5D Plane")]
        public bool lockToZPlane = true;
        public float planeZ = 0f;

        [Header("Layer")]
        public bool setPlayerLayerOnStart = true;
        public bool setPlayerLayerRecursively = true;
        public string playerLayerName = "Player";
        [Range(0, 31)] public int playerLayerFallback = 8;

        [Header("Body")]
        public bool freezeRotation = true;
        public bool overrideColliderMaterial = true;
        [Range(0f, 1f)] public float colliderFriction = 0f;
        [Range(0f, 1f)] public float colliderBounciness = 0f;

        private Rigidbody2D rb;
        private Collider2D bodyCollider;
        private PhysicsMaterial2D runtimeColliderMaterial;
        private ContactFilter2D groundFilter;
        private readonly RaycastHit2D[] castHits = new RaycastHit2D[8];
        private readonly ContactPoint2D[] contactPoints = new ContactPoint2D[16];
        private readonly Collider2D[] overlapResults = new Collider2D[8];
        private float moveInput;
        private bool grounded;
        private Vector2 groundNormal = Vector2.up;
        private float jumpPressedAt = -999f;
        private float lastGroundedAt = -999f;
        private float jumpHoldRemaining;
        private bool jumpHeld;
        private bool jumpCutApplied;
        private float groundedStickUntil = -999f;
        private bool usedTransientSupportGrounding;
        private float bestSupportCandidateNormalY = -1f;
        private float nearestSupportCandidateDistance = float.PositiveInfinity;
        private int supportCandidateHitCount;

        public bool IsGrounded => grounded;
        public Vector2 GroundNormal => groundNormal;
        public bool HasSupportGroundingAnomaly =>
            !grounded &&
            supportCandidateHitCount > 0 &&
            bestSupportCandidateNormalY > 0f;

        public string BuildGroundingDebugSnapshot(int maxEntries = 4)
        {
            StringBuilder sb = new StringBuilder(512);
            Vector2 velocity = rb ? rb.velocity : Vector2.zero;
            sb.Append("player=")
              .Append(name)
              .Append(" grounded=").Append(grounded)
              .Append(" vel=").Append(velocity.ToString("F3"))
              .Append(" groundNormal=").Append(groundNormal.ToString("F3"))
              .Append(" groundMask=0x").Append(groundMask.value.ToString("X8"))
              .Append(" lastGroundedAgo=").Append((Time.time - lastGroundedAt).ToString("F3"))
              .Append(" transientSupport=").Append(usedTransientSupportGrounding)
              .Append(" supportCandidateHits=").Append(supportCandidateHitCount)
              .Append(" supportCandidateNormalY=").Append(bestSupportCandidateNormalY.ToString("F3"));
            if (!float.IsNaN(nearestSupportCandidateDistance) && !float.IsInfinity(nearestSupportCandidateDistance))
                sb.Append(" supportCandidateDistance=").Append(nearestSupportCandidateDistance.ToString("F3"));

            if (!bodyCollider || !rb)
                return sb.ToString();

            int safeMaxEntries = Mathf.Max(1, maxEntries);
            int contactCount = rb.GetContacts(contactPoints);
            sb.Append(" contacts=").Append(contactCount).Append('[');
            AppendContacts(sb, contactCount, safeMaxEntries);
            sb.Append(']');

            float castDistance = Mathf.Max(
                0.01f,
                groundedCheckDistance + Mathf.Max(0f, extraGroundProbeDistance) + Mathf.Max(0f, -rb.velocity.y) * Time.fixedDeltaTime);
            int castCount = bodyCollider.Cast(Vector2.down, groundFilter, castHits, castDistance);
            sb.Append(" casts=").Append(castCount).Append('[');
            AppendCastHits(sb, castCount, safeMaxEntries);
            sb.Append(']');

            ContactFilter2D overlapFilter = new ContactFilter2D
            {
                useLayerMask = false,
                useTriggers = false
            };
            int overlapCount = bodyCollider.OverlapCollider(overlapFilter, overlapResults);
            sb.Append(" overlaps=").Append(overlapCount).Append('[');
            AppendOverlaps(sb, overlapCount, safeMaxEntries);
            sb.Append(']');

            return sb.ToString();
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<Collider2D>();

            if (setPlayerLayerOnStart)
            {
                int layer = TriLayerUtil.ResolveLayerOrFallback(playerLayerName, playerLayerFallback);
                if (setPlayerLayerRecursively)
                    TriLayerUtil.SetLayerRecursively(transform, layer);
                else
                    gameObject.layer = layer;
            }

            if (autoUseSupportLayerAsGroundMask)
            {
                int supportLayer = TriLayerUtil.ResolveLayerOrFallback(supportLayerName, supportLayerFallback);
                groundMask = 1 << supportLayer;
            }

            groundFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = groundMask,
                useTriggers = false
            };

            if (freezeRotation)
                rb.freezeRotation = true;

            if (overrideColliderMaterial && bodyCollider)
            {
                runtimeColliderMaterial = new PhysicsMaterial2D("PlayerMovementRuntime")
                {
                    friction = Mathf.Clamp01(colliderFriction),
                    bounciness = Mathf.Clamp01(colliderBounciness)
                };
                bodyCollider.sharedMaterial = runtimeColliderMaterial;
            }

            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            if (lockToZPlane)
            {
                Vector3 p = transform.position;
                p.z = planeZ;
                transform.position = p;
            }
        }

        void Update()
        {
            moveInput = Input.GetAxisRaw(horizontalAxis);
            if (Input.GetKeyDown(jumpKey))
                jumpPressedAt = Time.time;
            jumpHeld = Input.GetKey(jumpKey);
        }

        void FixedUpdate()
        {
            UpdateGroundedState();
            if (grounded)
            {
                lastGroundedAt = Time.time;
                groundedStickUntil = Time.time + Mathf.Max(0f, groundedStickGraceTime);
            }

            Vector2 velocity = rb.velocity;
            bool jumpedThisStep = TryConsumeBufferedJump(ref velocity);
            ApplyHorizontalMove(ref velocity);
            ApplyVariableJump(ref velocity);
            ApplyGroundAdhesion(ref velocity, jumpedThisStep);
            rb.velocity = velocity;

            if (lockToZPlane)
            {
                Vector3 p = transform.position;
                p.z = planeZ;
                transform.position = p;
            }
        }

        void UpdateGroundedState()
        {
            grounded = false;
            groundNormal = Vector2.up;
            usedTransientSupportGrounding = false;
            bestSupportCandidateNormalY = -1f;
            nearestSupportCandidateDistance = float.PositiveInfinity;
            supportCandidateHitCount = 0;
            if (!bodyCollider)
                return;

            float bestNormalY = -1f;
            int contactCount = rb.GetContacts(contactPoints);
            for (int i = 0; i < contactCount; i++)
            {
                ContactPoint2D cp = contactPoints[i];
                if (cp.collider == null)
                    continue;
                int layer = cp.collider.gameObject.layer;
                if ((groundMask.value & (1 << layer)) == 0)
                    continue;
                supportCandidateHitCount++;
                if (cp.normal.y > bestSupportCandidateNormalY)
                    bestSupportCandidateNormalY = cp.normal.y;
                if (cp.normal.y < minGroundNormalY)
                    continue;
                if (cp.normal.y <= bestNormalY)
                    continue;

                bestNormalY = cp.normal.y;
                grounded = true;
                groundNormal = cp.normal;
            }
            if (grounded)
                return;

            float castDistance = Mathf.Max(
                0.01f,
                groundedCheckDistance + Mathf.Max(0f, extraGroundProbeDistance) + Mathf.Max(0f, -rb.velocity.y) * Time.fixedDeltaTime);
            int hitCount = bodyCollider.Cast(
                Vector2.down,
                groundFilter,
                castHits,
                castDistance);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = castHits[i];
                if (hit.collider == null)
                    continue;
                supportCandidateHitCount++;
                if (hit.normal.y > bestSupportCandidateNormalY)
                    bestSupportCandidateNormalY = hit.normal.y;
                if (hit.distance < nearestSupportCandidateDistance)
                    nearestSupportCandidateDistance = hit.distance;
                if (hit.normal.y < minGroundNormalY)
                    continue;
                if (hit.normal.y <= bestNormalY)
                    continue;

                bestNormalY = hit.normal.y;
                grounded = true;
                groundNormal = hit.normal;
            }

            if (!grounded && ShouldUseTransientSupportGrounding())
            {
                grounded = true;
                groundNormal = Vector2.up;
                usedTransientSupportGrounding = true;
            }
        }

        bool ShouldUseTransientSupportGrounding()
        {
            if (!rb)
                return false;
            if (float.IsNaN(nearestSupportCandidateDistance) || float.IsInfinity(nearestSupportCandidateDistance))
                return false;
            if (supportCandidateHitCount <= 0)
                return false;
            if (bestSupportCandidateNormalY < Mathf.Clamp01(transientSupportMinNormalY))
                return false;
            if (Time.time - lastGroundedAt > Mathf.Max(0f, transientSupportGroundGraceTime))
                return false;
            if (rb.velocity.y > 1f)
                return false;

            float maxDistance = Mathf.Max(
                0.01f,
                groundedCheckDistance +
                Mathf.Max(0f, extraGroundProbeDistance) +
                Mathf.Max(0f, transientSupportExtraCastDistance));
            return nearestSupportCandidateDistance <= maxDistance;
        }

        bool TryConsumeBufferedJump(ref Vector2 velocity)
        {
            if (Time.time - jumpPressedAt > Mathf.Max(0f, jumpBufferTime))
                return false;
            if (Time.time - lastGroundedAt > Mathf.Max(0f, coyoteTime))
                return false;

            velocity.y = jumpVelocity;
            grounded = false;
            jumpPressedAt = -999f;
            lastGroundedAt = -999f;
            jumpHoldRemaining = Mathf.Max(0f, jumpHoldTime);
            jumpCutApplied = false;
            groundedStickUntil = -999f;
            return true;
        }

        void ApplyHorizontalMove(ref Vector2 velocity)
        {
            float accel = grounded ? moveAcceleration : moveAcceleration * airControlPercent;
            float maxDelta = Mathf.Max(0f, accel) * Time.fixedDeltaTime;

            if (!grounded || groundNormal.y < minGroundNormalY)
            {
                float targetX = moveInput * moveSpeed;
                velocity.x = Mathf.MoveTowards(velocity.x, targetX, maxDelta);
                return;
            }

            // When grounded on a slope, move along the tangent instead of world X to avoid reversal locking.
            Vector2 tangent = new Vector2(groundNormal.y, -groundNormal.x).normalized;
            if (tangent.x < 0f)
                tangent = -tangent;

            float currentAlong = Vector2.Dot(velocity, tangent);
            float targetAlong = moveInput * moveSpeed;
            float nextAlong = Mathf.MoveTowards(currentAlong, targetAlong, maxDelta);
            velocity += tangent * (nextAlong - currentAlong);
        }

        void ApplyVariableJump(ref Vector2 velocity)
        {
            if (velocity.y <= 0f)
            {
                jumpHoldRemaining = 0f;
                return;
            }

            if (jumpHeld && jumpHoldRemaining > 0f)
            {
                velocity.y += Mathf.Max(0f, jumpHoldAcceleration) * Time.fixedDeltaTime;
                jumpHoldRemaining -= Time.fixedDeltaTime;
                return;
            }

            if (!jumpHeld && !jumpCutApplied)
            {
                velocity.y *= Mathf.Clamp(jumpCutMultiplier, 0.05f, 1f);
                jumpCutApplied = true;
                jumpHoldRemaining = 0f;
            }
        }

        void ApplyGroundAdhesion(ref Vector2 velocity, bool jumpedThisStep)
        {
            if (jumpedThisStep)
                return;

            bool shouldStick = grounded || (Time.time <= groundedStickUntil && velocity.y <= 0.1f);
            if (!shouldStick)
                return;

            if (velocity.y <= 0f)
                velocity.y = -Mathf.Max(0.01f, groundedStickVelocity);
        }

        void OnDestroy()
        {
            if (runtimeColliderMaterial)
                Destroy(runtimeColliderMaterial);
        }

        void AppendContacts(StringBuilder sb, int contactCount, int maxEntries)
        {
            int appended = 0;
            for (int i = 0; i < contactCount && appended < maxEntries; i++)
            {
                ContactPoint2D cp = contactPoints[i];
                if (cp.collider == null)
                    continue;
                if (appended > 0)
                    sb.Append("; ");
                AppendColliderDescriptor(sb, cp.collider);
                sb.Append(" n=").Append(cp.normal.ToString("F2"));
                sb.Append(" sep=").Append(cp.separation.ToString("F3"));
                appended++;
            }
        }

        void AppendCastHits(StringBuilder sb, int castCount, int maxEntries)
        {
            int appended = 0;
            for (int i = 0; i < castCount && appended < maxEntries; i++)
            {
                RaycastHit2D hit = castHits[i];
                if (hit.collider == null)
                    continue;
                if (appended > 0)
                    sb.Append("; ");
                AppendColliderDescriptor(sb, hit.collider);
                sb.Append(" d=").Append(hit.distance.ToString("F3"));
                sb.Append(" n=").Append(hit.normal.ToString("F2"));
                appended++;
            }
        }

        void AppendOverlaps(StringBuilder sb, int overlapCount, int maxEntries)
        {
            int appended = 0;
            for (int i = 0; i < overlapCount && appended < maxEntries; i++)
            {
                Collider2D overlap = overlapResults[i];
                if (overlap == null || overlap == bodyCollider)
                    continue;
                if (appended > 0)
                    sb.Append("; ");
                AppendColliderDescriptor(sb, overlap);
                appended++;
            }
        }

        static void AppendColliderDescriptor(StringBuilder sb, Collider2D collider)
        {
            if (!collider)
            {
                sb.Append("<null>");
                return;
            }

            Rigidbody2D attachedBody = collider.attachedRigidbody;
            sb.Append(collider.name)
              .Append('/')
              .Append(collider.GetType().Name)
              .Append("@L").Append(collider.gameObject.layer);
            if (attachedBody)
                sb.Append('/').Append(attachedBody.bodyType);
        }
    }
}
