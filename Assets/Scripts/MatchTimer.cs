using Unity.Netcode;
using UnityEngine;
using TMPro;

public class MatchTimer : NetworkBehaviour
{
    [SerializeField] private TMP_Text timerText;

    private NetworkVariable<int> elapsedSeconds =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private double startTime;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            startTime = Time.unscaledTimeAsDouble;
            elapsedSeconds.Value = 0;
        }

        elapsedSeconds.OnValueChanged += OnTimeChanged;

        UpdateTimerText(elapsedSeconds.Value);
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer) return;

        int seconds = (int)(
            Time.unscaledTimeAsDouble - startTime
        );

        if (elapsedSeconds.Value != seconds)
            elapsedSeconds.Value = seconds;
    }

    private void OnTimeChanged(int oldValue, int newValue)
    {
        UpdateTimerText(newValue);
    }

    private void UpdateTimerText(int seconds)
    {
        if (timerText != null)
            timerText.text = seconds.ToString();
    }

    public override void OnNetworkDespawn()
    {
        elapsedSeconds.OnValueChanged -= OnTimeChanged;
    }
}