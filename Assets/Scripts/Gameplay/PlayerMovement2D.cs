using UnityEngine;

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
    private float moveInput;
    private bool grounded;
    private Vector2 groundNormal = Vector2.up;
    private float jumpPressedAt = -999f;
    private float lastGroundedAt = -999f;
    private float jumpHoldRemaining;
    private bool jumpHeld;
    private bool jumpCutApplied;
    private float groundedStickUntil = -999f;

    public bool IsGrounded => grounded;
    public Vector2 GroundNormal => groundNormal;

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
            if (hit.normal.y < minGroundNormalY)
                continue;
            if (hit.normal.y <= bestNormalY)
                continue;

            bestNormalY = hit.normal.y;
            grounded = true;
            groundNormal = hit.normal;
        }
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
}
