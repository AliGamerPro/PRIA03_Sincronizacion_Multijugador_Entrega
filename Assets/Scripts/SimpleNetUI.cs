using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SimpleNetUI : MonoBehaviour
{
    [SerializeField] private Button hostButton;
    [SerializeField] private Button clientButton;
    [SerializeField] private TMP_Text statusText;

    [Header("Limitacion")]
    [SerializeField, Min(1)] private int maxPlayersTotal = 2;

    private NetworkManager nm;
    private bool sessionActive;

    private void Start()
    {
        nm = NetworkManager.Singleton;

        hostButton.onClick.AddListener(StartHost);
        clientButton.onClick.AddListener(StartClient);

        UpdateStatus("Sin iniciar");
    }

    private void StartHost()
    {
        if (nm == null || nm.IsListening) return;

        nm.NetworkConfig.ConnectionApproval = true;

        nm.ConnectionApprovalCallback -= ApprovalCheck;
        nm.ConnectionApprovalCallback += ApprovalCheck;

        if (nm.StartHost())
        {
            sessionActive = true;
            LockButtons();
        }
        else
        {
            UpdateStatus("Error al iniciar Host");
        }
    }

    private void StartClient()
    {
        if (nm == null || nm.IsListening) return;

        if (nm.StartClient())
        {
            sessionActive = true;
            LockButtons();
            UpdateStatus("Conectando...");
        }
        else
        {
            UpdateStatus("Error al iniciar Client");
        }
    }

    private void ApprovalCheck(
        NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        int current = nm.ConnectedClientsList.Count;

        bool hasSlot = current < maxPlayersTotal;

        response.Approved = hasSlot;
        response.CreatePlayerObject = hasSlot;
        response.Pending = false;

        if (!hasSlot)
            response.Reason = "Servidor lleno";
    }

    private void Update()
    {
        if (nm == null || !sessionActive) return;

        if (!nm.IsListening)
        {
            sessionActive = false;

            hostButton.interactable = true;
            clientButton.interactable = true;

            UpdateStatus("Desconectado");
            return;
        }

        if (!nm.IsServer && !nm.IsConnectedClient)
            return;

        int count = 0;

        foreach (NetworkObject obj in
            nm.SpawnManager.SpawnedObjectsList)
        {
            if (obj.IsSpawned && obj.IsPlayerObject)
                count++;
        }

        UpdateStatus($"Jugadores: {count}/{maxPlayersTotal}");
    }

    private void LockButtons()
    {
        hostButton.interactable = false;
        clientButton.interactable = false;
    }

    private void UpdateStatus(string msg)
    {
        if (statusText != null)
            statusText.text = msg;
    }

    private void OnDestroy()
    {
        if (nm != null)
            nm.ConnectionApprovalCallback -= ApprovalCheck;

        if (hostButton != null)
            hostButton.onClick.RemoveListener(StartHost);

        if (clientButton != null)
            clientButton.onClick.RemoveListener(StartClient);
    }
}