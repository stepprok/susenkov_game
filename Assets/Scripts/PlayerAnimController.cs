using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Řídí animace hráče podle pohybu:
///   stání  → Idle
///   WASD   → Walk / Run (sprint)
///   mezerník → Jump
///   Ctrl / C → Crouch
///
/// Dej na stejný objekt jako Animator (nebo na root postavy).
/// V Animator Controlleru očekává parametry (vytvoř je, pokud chybí):
///   Float  "Speed"      – 0 = stání, >0.1 = chůze, >0.7 = běh
///   Bool   "IsGrounded"
///   Bool   "IsCrouching"
///   Trigger "Jump"
///
/// Volitelně: pokud máš CityPeople na postavě, palette se nemění – tenhle skript jen animace.
/// </summary>
[DefaultExecutionOrder(50)]
public class PlayerAnimController : MonoBehaviour
{
    [Header("Odkazy")]
    [Tooltip("Prázdné = hledá na tomto objektu / v dětech.")]
    public Animator animator;
    [Tooltip("Prázdné = CharacterController na rootu / rodiči.")]
    public CharacterController characterController;
    [Tooltip("Prázdné = bere se Keyboard (WASD).")]
    public Transform playerRoot;

    [Header("Vstup")]
    public Key crouchKey = Key.LeftCtrl;
    public Key crouchKeyAlt = Key.C;
    public Key sprintKey = Key.LeftShift;
    public Key jumpKey = Key.Space;

    [Header("Anim parametry (názvy v Animatoru)")]
    public string speedParam = "Speed";
    public string groundedParam = "IsGrounded";
    public string crouchParam = "IsCrouching";
    public string jumpParam = "Jump";

    [Header("Prahové hodnoty")]
    [Tooltip("Pod touto rychlostí = Idle.")]
    public float idleThreshold = 0.08f;
    [Tooltip("Nad touto horizontální rychlostí se bere sprint (Speed ~1).")]
    public float runSpeedThreshold = 4.2f;
    [Tooltip("Jak rychle se mísí Speed parametr.")]
    public float speedDamp = 8f;
    [Tooltip("Jak dlouho po odrazu ještě drží Jump (sekundy).")]
    public float jumpTriggerCooldown = 0.25f;

    [Header("Ground check (když není CharacterController.isGrounded spolehlivé)")]
    public Transform groundCheck;
    public float groundRadius = 0.28f;
    public LayerMask groundMask = ~0;

    // hashe parametrů (rychlejší než string každý frame)
    private int speedHash, groundedHash, crouchHash, jumpHash;
    private bool hasSpeed, hasGrounded, hasCrouch, hasJump;

    private float smoothSpeed;
    private float nextJumpTime;
    private bool wasGrounded = true;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (characterController == null)
            characterController = GetComponent<CharacterController>()
                ?? GetComponentInParent<CharacterController>();

        if (playerRoot == null)
            playerRoot = characterController != null ? characterController.transform : transform;

        CacheParams();
    }

    private void CacheParams()
    {
        hasSpeed = hasGrounded = hasCrouch = hasJump = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        speedHash = Animator.StringToHash(speedParam);
        groundedHash = Animator.StringToHash(groundedParam);
        crouchHash = Animator.StringToHash(crouchParam);
        jumpHash = Animator.StringToHash(jumpParam);

        foreach (var p in animator.parameters)
        {
            if (p.nameHash == speedHash && p.type == AnimatorControllerParameterType.Float) hasSpeed = true;
            if (p.nameHash == groundedHash && p.type == AnimatorControllerParameterType.Bool) hasGrounded = true;
            if (p.nameHash == crouchHash && p.type == AnimatorControllerParameterType.Bool) hasCrouch = true;
            if (p.nameHash == jumpHash && p.type == AnimatorControllerParameterType.Trigger) hasJump = true;
        }
    }

    private void Update()
    {
        if (animator == null) return;
        // během pauzy / menu neanimuj vstup
        if (Time.timeScale <= 0f) return;
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            // inventář / pauza – drž idle
            Apply(0f, true, false, false);
            return;
        }

        bool grounded = IsGrounded();
        bool crouching = IsCrouchingHeld();
        Vector2 move = ReadMoveInput();
        bool wantsMove = move.sqrMagnitude > 0.01f;
        bool sprint = IsSprintHeld() && wantsMove && !crouching;

        // horizontální rychlost z CharacterControlleru (spolehlivější než jen input)
        float horizSpeed = 0f;
        if (characterController != null)
        {
            Vector3 v = characterController.velocity;
            horizSpeed = new Vector3(v.x, 0f, v.z).magnitude;
        }
        else if (wantsMove)
        {
            horizSpeed = sprint ? runSpeedThreshold : runSpeedThreshold * 0.55f;
        }

        float targetSpeed = 0f;
        if (horizSpeed > idleThreshold || wantsMove)
        {
            if (crouching) targetSpeed = 0.25f;          // cupnutá chůze
            else if (sprint || horizSpeed >= runSpeedThreshold) targetSpeed = 1f;
            else targetSpeed = 0.5f;                     // chůze
        }

        // Jump: mezerník právě stisknutý, nebo odlepení od země
        bool jumpNow = false;
        if (Time.time >= nextJumpTime)
        {
            if (wasGrounded && !grounded)
            {
                jumpNow = true;
                nextJumpTime = Time.time + jumpTriggerCooldown;
            }
            else if (grounded && IsJumpPressed())
            {
                jumpNow = true;
                nextJumpTime = Time.time + jumpTriggerCooldown;
            }
        }
        wasGrounded = grounded;

        Apply(targetSpeed, grounded, crouching, jumpNow);
    }

    private void Apply(float targetSpeed, bool grounded, bool crouching, bool jump)
    {
        smoothSpeed = Mathf.MoveTowards(smoothSpeed, targetSpeed, speedDamp * Time.deltaTime);

        if (hasSpeed) animator.SetFloat(speedHash, smoothSpeed);
        if (hasGrounded) animator.SetBool(groundedHash, grounded);
        if (hasCrouch) animator.SetBool(crouchHash, crouching);
        if (hasJump && jump) animator.SetTrigger(jumpHash);
    }

    private bool IsGrounded()
    {
        if (characterController != null && characterController.isGrounded)
            return true;

        Vector3 origin;
        if (groundCheck != null) origin = groundCheck.position;
        else if (playerRoot != null) origin = playerRoot.position + Vector3.up * 0.1f;
        else origin = transform.position + Vector3.up * 0.1f;

        return Physics.CheckSphere(origin, groundRadius, groundMask, QueryTriggerInteraction.Ignore);
    }

    private static Vector2 ReadMoveInput()
    {
        var kb = Keyboard.current;
        if (kb == null) return Vector2.zero;

        float x = 0f, y = 0f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
        Vector2 v = new Vector2(x, y);
        if (v.sqrMagnitude > 1f) v.Normalize();
        return v;
    }

    private bool IsCrouchingHeld()
    {
        var kb = Keyboard.current;
        if (kb == null) return false;
        return kb[crouchKey].isPressed || kb[crouchKeyAlt].isPressed;
    }

    private bool IsSprintHeld()
    {
        var kb = Keyboard.current;
        return kb != null && kb[sprintKey].isPressed;
    }

    private bool IsJumpPressed()
    {
        var kb = Keyboard.current;
        return kb != null && kb[jumpKey].wasPressedThisFrame;
    }
}
