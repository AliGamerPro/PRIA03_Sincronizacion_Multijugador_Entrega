using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterMotorCC))]
public class NetPredictedController : NetworkBehaviour
{
    [Header("Network")]
    [SerializeField] private float reconciliationThreshold = 0.05f;
    [SerializeField] private float interpolationSpeed = 15f;

    private CharacterMotorCC motor;
    private PlayerInput playerInput;

    private float tickDelta;
    private uint sequence;
    private uint lastProcessedInput;

    private Vector3 targetPosition;
    private bool receivedSnapshot;

    private struct InputCmd
    {
        public uint sequence;
        public Vector2 move;
        public bool jump;

        public Vector3 predictedPosition;
        public float predictedVelocityY;
        public Vector3 predictedExternalVelocity;
        public bool predictedGrounded;
    }

    private struct Snapshot
    {
        public uint sequence;
        public Vector3 position;
        public float velocityY;
        public Vector3 externalVelocity;
        public bool grounded;
    }

    private readonly List<InputCmd> pendingInputs =
        new List<InputCmd>();

    private readonly Queue<InputCmd> serverInputs =
        new Queue<InputCmd>();

    private void Awake()
    {
        motor = GetComponent<CharacterMotorCC>();
        playerInput = GetComponent<PlayerInput>();
    }

    public override void OnNetworkSpawn()
    {
        playerInput.enabled = IsOwner;

        tickDelta = 1f / NetworkManager.NetworkConfig.TickRate;

        if (IsServer)
        {
            motor.Teleport(
                motor.ChooseSpawnPosition(OwnerClientId)
            );
        }

        targetPosition = motor.Position;

        NetworkManager.NetworkTickSystem.Tick += OnNetworkTick;
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager != null &&
            NetworkManager.NetworkTickSystem != null)
        {
            NetworkManager.NetworkTickSystem.Tick -= OnNetworkTick;
        }

        pendingInputs.Clear();
        serverInputs.Clear();
    }

    private void OnNetworkTick()
    {
        if (!IsSpawned) return;

        if (IsOwner)
        {
            InputCmd cmd = new InputCmd
            {
                sequence = ++sequence,
                move = motor.ReadMoveInput(),
                jump = motor.ConsumeJump()
            };

            if (IsServer)
            {
                serverInputs.Enqueue(cmd);
            }
            else if (receivedSnapshot)
            {
                motor.SimulateTick(
                    cmd.move,
                    cmd.jump,
                    tickDelta
                );

                SavePrediction(ref cmd);

                pendingInputs.Add(cmd);

                SubmitInputRpc(
                    cmd.sequence,
                    cmd.move,
                    cmd.jump
                );
            }
        }

        if (IsServer)
            SimulateServer();
    }

    private void SavePrediction(ref InputCmd cmd)
    {
        cmd.predictedPosition = motor.Position;
        cmd.predictedVelocityY = motor.VelocityY;
        cmd.predictedExternalVelocity = motor.ExternalVelocity;
        cmd.predictedGrounded = motor.IsGrounded;
    }

    [Rpc(SendTo.Server, RequireOwnership = true)]
    private void SubmitInputRpc(
        uint inputSequence,
        Vector2 move,
        bool jump)
    {
        if (serverInputs.Count >= 120) return;

        if (float.IsNaN(move.x) || float.IsNaN(move.y) ||
            float.IsInfinity(move.x) || float.IsInfinity(move.y))
            return;

        serverInputs.Enqueue(new InputCmd
        {
            sequence = inputSequence,
            move = Vector2.ClampMagnitude(move, 1f),
            jump = jump
        });
    }

    private void SimulateServer()
    {
        if (serverInputs.Count > 0)
        {
            InputCmd cmd = serverInputs.Dequeue();

            lastProcessedInput = cmd.sequence;

            motor.SimulateTick(
                cmd.move,
                cmd.jump,
                tickDelta
            );
        }
        else
        {
            motor.SimulateTick(
                Vector2.zero,
                false,
                tickDelta
            );
        }

        if (motor.Position.y < -5f)
        {
            motor.Teleport(
                motor.ChooseSpawnPosition(OwnerClientId)
            );

            motor.VelocityY = 0f;
            motor.ExternalVelocity = Vector3.zero;
        }

        SendSnapshotRpc(
            lastProcessedInput,
            motor.Position,
            motor.VelocityY,
            motor.ExternalVelocity,
            motor.IsGrounded
        );
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void SendSnapshotRpc(
        uint processedSequence,
        Vector3 position,
        float velocityY,
        Vector3 externalVelocity,
        bool grounded)
    {
        if (IsServer) return;

        Snapshot snapshot = new Snapshot
        {
            sequence = processedSequence,
            position = position,
            velocityY = velocityY,
            externalVelocity = externalVelocity,
            grounded = grounded
        };

        if (!receivedSnapshot)
        {
            motor.RestoreState(
                position,
                velocityY,
                externalVelocity,
                grounded
            );

            receivedSnapshot = true;
        }

        if (IsOwner)
        {
            Reconcile(snapshot);
        }
        else
        {
            targetPosition = snapshot.position;
        }
    }

    private void Reconcile(Snapshot snapshot)
    {
        int index = pendingInputs.FindIndex(
            cmd => cmd.sequence == snapshot.sequence
        );

        bool predictionCorrect = false;

        if (index >= 0)
        {
            InputCmd predicted = pendingInputs[index];

            predictionCorrect =
                Vector3.Distance(
                    predicted.predictedPosition,
                    snapshot.position
                ) <= reconciliationThreshold
                &&
                Mathf.Abs(
                    predicted.predictedVelocityY -
                    snapshot.velocityY
                ) <= 0.1f
                &&
                Vector3.Distance(
                    predicted.predictedExternalVelocity,
                    snapshot.externalVelocity
                ) <= 0.1f
                &&
                predicted.predictedGrounded ==
                snapshot.grounded;
        }

        pendingInputs.RemoveAll(
            cmd => cmd.sequence <= snapshot.sequence
        );

        if (predictionCorrect)
            return;

        if (pendingInputs.Count == 0 &&
            Vector3.Distance(
                motor.Position,
                snapshot.position
            ) <= reconciliationThreshold
            &&
            Mathf.Abs(
                motor.VelocityY - snapshot.velocityY
            ) <= 0.1f
            &&
            Vector3.Distance(
                motor.ExternalVelocity,
                snapshot.externalVelocity
            ) <= 0.1f
            &&
            motor.IsGrounded == snapshot.grounded)
        {
            return;
        }

        motor.RestoreState(
            snapshot.position,
            snapshot.velocityY,
            snapshot.externalVelocity,
            snapshot.grounded
        );

        for (int i = 0; i < pendingInputs.Count; i++)
        {
            InputCmd cmd = pendingInputs[i];

            motor.SimulateTick(
                cmd.move,
                cmd.jump,
                tickDelta
            );

            SavePrediction(ref cmd);

            pendingInputs[i] = cmd;
        }
    }

    private void Update()
    {
        if (!IsSpawned || IsOwner || IsServer ||
            !receivedSnapshot) return;

        if (Vector3.Distance(
            motor.Position, targetPosition) > 4f)
        {
            motor.Teleport(targetPosition);
            return;
        }

        Vector3 position = Vector3.Lerp(
            motor.Position,
            targetPosition,
            Time.deltaTime * interpolationSpeed
        );

        motor.Teleport(position);
    }
}