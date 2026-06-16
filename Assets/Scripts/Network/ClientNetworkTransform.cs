using Unity.Netcode.Components;
using UnityEngine;

/// <summary>
/// PHASE 6 — Owner-authoritative NetworkTransform.
///
/// The stock <see cref="NetworkTransform"/> is server-authoritative, which means a
/// client moving its own player locally would be snapped back by the server. This
/// subclass makes the transform owner-authoritative so each player can drive their
/// own movement and have it replicated to everyone else.
///
/// Used on the networked Player prefab.
/// </summary>
[DisallowMultipleComponent]
public class ClientNetworkTransform : NetworkTransform
{
    /// <summary>Returning false makes this transform owner-authoritative.</summary>
    protected override bool OnIsServerAuthoritative() => false;
}
