using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("Snelheid waarmee de speler begint")]
    public float forwardSpeed = 7f;
    [Tooltip("Hoeveel de snelheid per seconde toeneemt")]
    public float speedIncreasePerSecond = 0.15f;
    [Tooltip("Hoger dan dit wordt de snelheid nooit")]
    public float maxForwardSpeed = 14f;
    public float laneDistance = 3f;
    public float laneSwitchSpeed = 10f;
    public float laneOffset = 3f;

    [Header("Jump")]
    public float jumpForce = 7f;
    private Rigidbody rb;
    private bool isGrounded = true;

    [Header("Slide")]
    public float slideDuration = 0.8f;
    [Tooltip("Hoe hard je naar beneden gaat als je in de lucht op sliden drukt")]
    public float fastFallSpeed = 25f;
    private bool isSliding;
    private bool slideQueued; // in de lucht op sliden gedrukt: sliden zodra je landt
    private CapsuleCollider col;
    private float originalHeight;
    private Vector3 originalCenter;

    [Header("Lanes")]
    public Transform[] laneMarkers;
    private int currentLane = 1;
    private Vector3 targetPosition;

    [Header("Animation")]
    public Animator animator;

    [Header("Collision Settings")]
    public string obstacleTag = "Obstacle";

    private PlayerControls controls;

    private void Awake()
    {
        controls = new PlayerControls();
        controls.Player.Move.performed += ctx => OnMove(ctx);
        controls.Player.Jump.performed += ctx => OnJump(ctx);
        controls.Player.Duck.performed += ctx => OnSlide(ctx);
    }

    private void OnEnable() => controls.Enable();
    private void OnDisable() => controls.Disable();

    private void Start()
    {
        rb = GetComponent<Rigidbody>();

        // Setup lane markers
        if (laneMarkers != null && laneMarkers.Length >= 3)
        {
            System.Array.Sort(laneMarkers, (a, b) => a.position.x.CompareTo(b.position.x));
            laneDistance = Mathf.Abs(laneMarkers[2].position.x - laneMarkers[1].position.x);
            laneOffset = laneMarkers[1].position.x;
        }

        targetPosition = transform.position;
        targetPosition.x = laneOffset + (currentLane - 1) * laneDistance;

        // animator start
        if (animator != null)
        {
            animator.SetBool("StartRunning", true);
            animator.SetBool("IsRunning", true);
        }

        if (ScoreManager.Instance != null)
            ScoreManager.Instance.isRunning = true;

        col = GetComponent<CapsuleCollider>();
        if (col == null) col = GetComponentInChildren<CapsuleCollider>();
        originalHeight = col.height;
        originalCenter = col.center;
    }

    private void Update()
    {
        // Steeds iets sneller (stopt bij game over, want dan is forwardSpeed 0)
        if (forwardSpeed > 0f)
            forwardSpeed = Mathf.Min(forwardSpeed + speedIncreasePerSecond * Time.deltaTime, maxForwardSpeed);

        // Forward movement
        transform.Translate(Vector3.forward * forwardSpeed * Time.deltaTime);

        // Smooth lane transition
        targetPosition = new Vector3(
            laneOffset + (currentLane - 1) * laneDistance,
            transform.position.y,
            transform.position.z
        );

        transform.position = Vector3.Lerp(transform.position, targetPosition, laneSwitchSpeed * Time.deltaTime);
    }

    private void LateUpdate()
    {
        if (!isSliding) return;

        float newHeight = originalHeight * 0.5f;
        col.height = newHeight;
        col.center = new Vector3(originalCenter.x, originalCenter.y - (originalHeight - newHeight) / 2f, originalCenter.z);
    }

    // -----------------------
    // Input Handling
    // -----------------------

    private void OnMove(InputAction.CallbackContext ctx)
    {
        if (!ctx.performed) return;

        Vector2 input = ctx.ReadValue<Vector2>();

        // Tijdens de tutorial mag je alleen de gevraagde kant op
        if (input.x > 0.5f)
        {
            if (!TutorialScript.IsActionAllowed(TutorialAction.Right)) return;
            if (currentLane < 2) currentLane++;
            TutorialScript.NotifyActionUsed(TutorialAction.Right);
        }
        else if (input.x < -0.5f)
        {
            if (!TutorialScript.IsActionAllowed(TutorialAction.Left)) return;
            if (currentLane > 0) currentLane--;
            TutorialScript.NotifyActionUsed(TutorialAction.Left);
        }
    }

    private void OnJump(InputAction.CallbackContext ctx)
    {
        if (!TutorialScript.IsActionAllowed(TutorialAction.Jump)) return;

        if (ctx.performed && isGrounded)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            isGrounded = false;

            animator.SetTrigger("IsJumping");
            TutorialScript.NotifyActionUsed(TutorialAction.Jump);
        }
    }

    private void OnSlide(InputAction.CallbackContext ctx)
    {
        if (!ctx.performed || isSliding)
            return;

        if (!TutorialScript.IsActionAllowed(TutorialAction.Slide)) return;
        TutorialScript.NotifyActionUsed(TutorialAction.Slide);

        if (!isGrounded)
        {
            // In de lucht: snel naar de grond en sliden zodra je landt
            Vector3 v = rb.linearVelocity;
            v.y = -fastFallSpeed;
            rb.linearVelocity = v;
            slideQueued = true;
            return;
        }

        StartSlide();
    }

    private void StartSlide()
    {
        slideQueued = false;
        if (isSliding || forwardSpeed <= 0f) return;

        animator.SetTrigger("IsSliding");
        StartCoroutine(SlideRoutine());
    }

    private IEnumerator SlideRoutine()
    {
        isSliding = true;

        Debug.Log("SLIDE START op tijd " + Time.time.ToString("F2"));

        col.height = originalHeight * 0.35f;
        col.center = new Vector3(originalCenter.x, originalCenter.y - originalHeight * 0.325f, originalCenter.z);

        yield return null;
        yield return new WaitForSeconds(0.2f);

        yield return new WaitForSeconds(slideDuration);

        while (HeadBlocked())
        yield return null;

        col.height = originalHeight;
        col.center = originalCenter;
        isSliding = false;

        Debug.Log("SLIDE EINDE op tijd " + Time.time.ToString("F2"));
    }

    private bool HeadBlocked()
    {
        float standingHeight = originalHeight * col.transform.lossyScale.y;
        float extra = standingHeight - col.bounds.size.y;
        Vector3 origin = new Vector3(col.bounds.center.x, col.bounds.max.y - 0.05f, col.bounds.center.z);

        if (Physics.Raycast(origin, Vector3.up, out RaycastHit hit, extra + 0.1f))
            return hit.collider.CompareTag("Obstacle");

        return false;
    }

    // -----------------------
    // Collision Handling
    // -----------------------

    private void OnCollisionEnter(Collision collision)
    {

        if (collision.gameObject.CompareTag("Ground"))
        {
            isGrounded = true;
            if (slideQueued)
                StartSlide();
            return;
        }

        if (IsObstacle(collision))
        {
            animator.SetTrigger("ObstacleLeftEncountered");
            animator.SetTrigger("ObstacleRightEncountered");
            animator.SetTrigger("ObstacleLeftEncountered");

            GameOver();
        }
    }

    // Vangnet: als je tegen een obstakel aan blijft drukken (bijv. van de zijkant
    // tijdens het wisselen van baan) en de eerste botsing werd gemist, toch af gaan.
    private void OnCollisionStay(Collision collision)
    {
        if (!isDead && IsObstacle(collision))
            GameOver();
    }

    private bool IsObstacle(Collision collision)
    {
        // De tag kan op de collider zelf of op het object met de Rigidbody zitten
        return collision.collider.CompareTag(obstacleTag) || collision.gameObject.CompareTag(obstacleTag);
    }

    private bool isDead;

    private void GameOver()
    {
        if (isDead) return;
        isDead = true;

        Debug.Log("Speler af door botsing met obstakel");

        if (ScoreManager.Instance != null)
            ScoreManager.Instance.isRunning = false;

        forwardSpeed = 0f;

        if (rb != null) rb.linearVelocity = Vector3.zero;

        if (animator != null) animator.SetBool("IsRunning", false);

        if (BikeGameManager.Instance != null)
            BikeGameManager.Instance.EndGame();
        else
            UnityEngine.SceneManagement.SceneManager.LoadScene("GameOver");
    }
}

