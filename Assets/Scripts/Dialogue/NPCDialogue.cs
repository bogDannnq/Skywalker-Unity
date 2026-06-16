using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PHASE 4 — Friendly NPC with Proximity Dialogue.
///
/// When the player enters this NPC's trigger, a floating "Press [Interact]"
/// prompt is shown. Pressing the Interact action opens the shared
/// <see cref="DialogueManager"/> panel with this NPC's lines and multiple-choice
/// buttons (which freeze the player while open).
/// </summary>
[RequireComponent(typeof(Collider))]
public class NPCDialogue : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string npcName = "Villager";

    [Header("Dialogue")]
    [TextArea]
    [SerializeField]
    private string[] lines =
    {
        "Hello there, traveller!",
        "These ruins are dangerous. Watch out for the creatures lurking about.",
        "Is there anything you'd like to know?"
    };

    [SerializeField]
    private DialogueManager.Choice[] choices =
    {
        new DialogueManager.Choice { choiceText = "Where am I?",       response = "You stand in the old proving grounds. Few return from the eastern chamber." },
        new DialogueManager.Choice { choiceText = "Any advice?",       response = "Collect the gems, mind the chasm, and keep your blade ready." },
        new DialogueManager.Choice { choiceText = "Goodbye.",          response = "" }
    };

    [Header("Detection")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Optional world-space prompt shown when the player is in range.")]
    [SerializeField] private GameObject interactPrompt;

    private bool _playerInRange;
    private InputAction _interactAction;

    private void Reset()
    {
        var col = GetComponent<Collider>();
        col.isTrigger = true;
    }

    private void Start()
    {
        var actions = InputSystem.actions;
        if (actions != null)
            _interactAction = actions.FindAction("Interact");

        if (interactPrompt != null)
            interactPrompt.SetActive(false);
    }

    private void Update()
    {
        if (!_playerInRange)
            return;

        // Don't reopen while a dialogue is already showing.
        bool dialogueOpen = DialogueManager.Instance != null && DialogueManager.Instance.IsOpen;
        if (interactPrompt != null)
            interactPrompt.SetActive(!dialogueOpen);

        if (!dialogueOpen && _interactAction != null && _interactAction.WasPressedThisFrame())
            OpenDialogue();
    }

    public void OpenDialogue()
    {
        if (DialogueManager.Instance == null)
        {
            Debug.LogWarning("[NPCDialogue] No DialogueManager in scene.", this);
            return;
        }
        DialogueManager.Instance.StartDialogue(npcName, lines, choices);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag))
            _playerInRange = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            _playerInRange = false;
            if (interactPrompt != null)
                interactPrompt.SetActive(false);
        }
    }
}
