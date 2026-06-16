using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// PHASE 6 — Lightweight Network Chat.
///
/// Lives on the networked Player prefab. The owning client calls <see cref="Send"/>,
/// which routes the text to the server via an RPC; the server broadcasts it to every
/// client, where it is raised through the static <see cref="MessageReceived"/> event
/// for the chat UI to display.
///
/// Uses <see cref="FixedString128Bytes"/> for the message payload, which Netcode can
/// serialise directly across the wire.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class NetworkChat : NetworkBehaviour
{
    /// <summary>The local owner's chat instance, used by the chat UI to send.</summary>
    public static NetworkChat LocalInstance { get; private set; }

    /// <summary>Raised on every client when a chat message arrives (already formatted).</summary>
    public static event Action<string> MessageReceived;

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
            LocalInstance = this;
    }

    public override void OnNetworkDespawn()
    {
        if (LocalInstance == this)
            LocalInstance = null;
    }

    /// <summary>Called by the local UI to send a chat line.</summary>
    public void Send(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        // Trim to fit the fixed-size buffer.
        if (message.Length > 100)
            message = message.Substring(0, 100);

        SubmitMessageRpc(new FixedString128Bytes(message));
    }

    [Rpc(SendTo.Server)]
    private void SubmitMessageRpc(FixedString128Bytes message, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;
        var formatted = new FixedString128Bytes($"Player {senderId}: {message}");
        BroadcastMessageRpc(formatted);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void BroadcastMessageRpc(FixedString128Bytes message)
    {
        MessageReceived?.Invoke(message.ToString());
    }
}
