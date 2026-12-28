using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class Attack : NetworkBehaviour
{
    [Header("Attack")]
    [SerializeField] private float attackRange = 2f;
    [SerializeField] private float pushForce = 6f;
    [SerializeField] private float cooldown = 0.5f;
    [SerializeField] private int damage = 10;

    private float lastAttackTime = -Mathf.Infinity;
    private float lastServerAttackTime = -Mathf.Infinity;

    private CharacterMotorCC _cm;

    private void Awake()
    {
        _cm = GetComponent<CharacterMotorCC>();
    }

    public void OnAttack(InputValue value)
    {
        if (!IsSpawned || !IsOwner) return;
        if (!value.isPressed) return;
        if (Time.time - lastAttackTime < cooldown) return;

        lastAttackTime = Time.time;

        AttackServerRpc();
    }

    [Rpc(SendTo.Server, RequireOwnership = true)]
    private void AttackServerRpc()
    {
        if (Time.time - lastServerAttackTime < cooldown)
            return;

        lastServerAttackTime = Time.time;

        Vector3 pos = transform.position;

        Collider[] hits = Physics.OverlapSphere(
            pos + transform.forward, attackRange
        );

        HashSet<CharacterMotorCC> attackedPlayers =
            new HashSet<CharacterMotorCC>();

        foreach (Collider c in hits)
        {
            CharacterMotorCC motor =
                c.GetComponentInParent<CharacterMotorCC>();

            if (motor == null || motor == _cm)
                continue;

            if (!attackedPlayers.Add(motor))
                continue;

            Vector3 dir =
                (motor.transform.position - pos).normalized;

            motor.ApplyExternalForce(dir * pushForce);

            PlayerStats stats = motor.GetComponent<PlayerStats>();

            if (stats != null)
            {
                stats.ServerSetHealth(stats.Health - damage);
            }
        }
    }
}
