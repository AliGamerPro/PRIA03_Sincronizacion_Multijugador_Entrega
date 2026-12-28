using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInput))]
public sealed class CharacterMotorCC : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField] private Transform spawnRoot;
    [SerializeField] private Vector3 fallbackSpawnOffset =
        new Vector3(0f, 1f, 0f);

    [Header("Movement (Horizontal)")]
    [SerializeField] private float speed = 6f;
    [SerializeField] private float deadZone = 0.12f;

    [Header("Movement (Vertical)")]
    [SerializeField] private float gravity = -25f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float maxFallSpeed = 35f;
    [SerializeField] private float groundedStickDown = 2f;

    private CharacterController _cc;
    private PlayerInput _pi;

    private Vector2 _moveInput;
    private bool _jumpPressed;
    private bool _grounded;

    private Vector3 externalVelocity;

    private float _velY;
    private Transform[] spawnPoints;

    public Vector3 Position => transform.position;

    public float VelocityY
    {
        get => _velY;
        set => _velY = value;
    }

    public Vector3 ExternalVelocity
    {
        get => externalVelocity;
        set => externalVelocity = value;
    }

    public bool IsGrounded => _grounded;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _pi = GetComponent<PlayerInput>();

        if (spawnRoot == null)
        {
            GameObject suelo = GameObject.Find("Suelo");

            if (suelo != null)
                spawnRoot = suelo.transform;
        }

        CacheSpawnPoints();
    }

    private void CacheSpawnPoints()
    {
        if (spawnRoot == null) return;

        List<Transform> list = new List<Transform>();

        for (int i = 0; i < spawnRoot.childCount; i++)
        {
            Transform child = spawnRoot.GetChild(i);

            if (child.CompareTag("Spawn"))
                list.Add(child);
        }

        spawnPoints = list.ToArray();
    }

    public void OnMove(InputValue value)
    {
        _moveInput = value.Get<Vector2>();
    }

    public void OnJump(InputValue value)
    {
        if (value.isPressed)
            _jumpPressed = true;
    }

    public Vector2 ReadMoveInput()
    {
        return _moveInput;
    }

    public bool ConsumeJump()
    {
        bool jump = _jumpPressed;
        _jumpPressed = false;
        return jump;
    }

    public Vector3 SimulateTick(Vector2 move, bool jump, float dt)
    {
        Vector2 m = NormalizeInput(move);

        Vector3 dir = new Vector3(m.x, 0f, m.y);

        if (dir.sqrMagnitude > 1f)
            dir.Normalize();

        bool grounded = IsGrounded;

        if (grounded && _velY < 0f)
            _velY = -groundedStickDown;

        if (jump && grounded)
        {
            float g = Mathf.Abs(gravity);
            _velY = Mathf.Sqrt(2f * g * jumpHeight);
        }

        _velY += gravity * dt;
        _velY = Mathf.Max(_velY, -maxFallSpeed);

        Vector3 delta =
            (dir * speed + Vector3.up * _velY
            + externalVelocity) * dt;

        if (_cc != null && _cc.enabled)
        {
            CollisionFlags flags = _cc.Move(delta);

            _grounded =
                (flags & CollisionFlags.Below) != 0;
        }
        else
        {
            transform.position += delta;
            _grounded = false;
        }

        externalVelocity = Vector3.Lerp(
            externalVelocity, Vector3.zero, dt * 5f
        );

        return transform.position;
    }

    public void Teleport(Vector3 pos)
    {
        bool wasEnabled = _cc != null && _cc.enabled;

        if (_cc != null)
            _cc.enabled = false;

        transform.position = pos;

        if (_cc != null)
            _cc.enabled = wasEnabled;

        _grounded = false;
    }

    public void RestoreState(
        Vector3 pos,
        float velocityY,
        Vector3 force,
        bool grounded)
    {
        Teleport(pos);

        _velY = velocityY;
        externalVelocity = force;
        _grounded = grounded;
    }

    public Vector3 ChooseSpawnPosition(ulong clientId)
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            int index = (int)(clientId % (ulong)spawnPoints.Length);
            return spawnPoints[index].position;
        }

        return transform.position + fallbackSpawnOffset;
    }

    private Vector2 NormalizeInput(Vector2 m)
    {
        if (m.sqrMagnitude < deadZone * deadZone)
            return Vector2.zero;

        if (m.sqrMagnitude > 1f)
            m.Normalize();

        return m;
    }

    public void ApplyExternalForce(Vector3 force)
    {
        externalVelocity += force;
    }
}