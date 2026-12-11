using UnityEngine;

public class SimpleNPCWalker : MonoBehaviour
{
    [Header("Pohyb")]
    public float speed = 1.5f;
    public float turnSpeed = 5f;
    public float wanderRadius = 25f;
    public float minWait = 1f;
    public float maxWait = 4f;
    public float groundOffset = 0f;
    public LayerMask groundMask = ~0;
    public float maxStepHeight = 0.6f;

    [Header("Animator")]
    public string speedParam = "Speed";
    public bool paramIsBool = false;

    private Vector3 home;
    private Vector3 target;
    private float waitTimer;
    private float stuckTimer;
    private Animator anim;
    private bool animParamExists;
    private int animParamHash;
    private float nextGroundCheck;
    private float cachedGroundY;
    private bool hasCachedGround;

    void Start()
    {
        home = transform.position;
        anim = GetComponentInChildren<Animator>();
        CacheAnimParam();

        // vypni Rigidbody, aby se nepral s pohybem
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        waitTimer = Random.Range(0f, 2f);   // ať nevyrazí všichni naráz
        PickTarget();
    }

    void Update()
    {
        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            SetAnim(0f);
            return;
        }

        Vector3 flatDir = target - transform.position;
        flatDir.y = 0f;

        if (flatDir.sqrMagnitude < 0.36f)
        {
            waitTimer = Random.Range(minWait, maxWait);
            hasCachedGround = false;
            PickTarget();
            return;
        }

        flatDir.Normalize();
        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.LookRotation(flatDir), turnSpeed * Time.deltaTime);

        // jde jen dopředu tam, kam je otočený
        Vector3 move = transform.forward;
        move.y = 0f;
        move.Normalize();
        Vector3 next = transform.position + move * speed * Time.deltaTime;

        // raycast na zem jen ~10×/s místo každý frame (× počet NPC)
        float groundY;
        if (Time.time >= nextGroundCheck || !hasCachedGround)
        {
            nextGroundCheck = Time.time + 0.1f;
            hasCachedGround = TryGround(next, out cachedGroundY);
        }
        groundY = cachedGroundY;

        if (hasCachedGround &&
            Mathf.Abs(groundY - transform.position.y) < maxStepHeight)
        {
            next.y = groundY + groundOffset;
            transform.position = next;
            SetAnim(speed);
            stuckTimer = 0f;
        }
        else
        {
            stuckTimer += Time.deltaTime;
            SetAnim(0f);
            if (stuckTimer > 0.3f)
            {
                stuckTimer = 0f;
                hasCachedGround = false;
                PickTarget();
            }
        }
    }

    void PickTarget()
    {
        for (int i = 0; i < 15; i++)
        {
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(5f, wanderRadius);
            Vector3 p = home + new Vector3(r.x, 0f, r.y);
            if (TryGround(p, out float y) && Mathf.Abs(y - transform.position.y) < 5f)
            {
                target = new Vector3(p.x, y, p.z);
                return;
            }
        }
        target = transform.position;
    }

    bool TryGround(Vector3 pos, out float y)
    {
        Vector3 origin = new Vector3(pos.x, transform.position.y + 3f, pos.z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 10f, groundMask,
            QueryTriggerInteraction.Ignore))
        {
            y = hit.point.y;
            return true;
        }
        y = 0f;
        return false;
    }

    void CacheAnimParam()
    {
        animParamExists = false;
        if (anim == null || anim.runtimeAnimatorController == null) return;

        animParamHash = Animator.StringToHash(speedParam);
        foreach (var p in anim.parameters)
        {
            if (p.nameHash == animParamHash) { animParamExists = true; break; }
        }
    }

    void SetAnim(float s)
    {
        if (!animParamExists) return;
        if (paramIsBool) anim.SetBool(animParamHash, s > 0.01f);
        else anim.SetFloat(animParamHash, s);
    }
}