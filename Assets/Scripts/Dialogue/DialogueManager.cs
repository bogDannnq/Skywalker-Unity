using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PHASE 4 — Dialogue Manager.
///
/// A scene singleton that drives a single dialogue UI panel: speaker name, the
/// current line, a "Continue" button to advance sequential lines, and a set of
/// dynamically-created multiple-choice buttons shown at the end of the lines.
///
/// While a dialogue is open it freezes the player (via <see cref="ThirdPersonController"/>)
/// and unlocks the cursor so the player can click choices. Closing the dialogue
/// restores movement and the locked/hidden cursor.
/// </summary>
public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text nameLabel;
    [SerializeField] private TMP_Text lineLabel;
    [SerializeField] private Button continueButton;
    [SerializeField] private TMP_Text continueButtonLabel;
    [Tooltip("Parent transform that choice buttons are instantiated under.")]
    [SerializeField] private RectTransform choicesContainer;
    [Tooltip("A disabled Button used as a template; cloned for each choice.")]
    [SerializeField] private Button choiceButtonTemplate;

    [Serializable]
    public class Choice
    {
        [Tooltip("Text shown on the choice button.")]
        public string choiceText;
        [TextArea]
        [Tooltip("NPC's reply after the choice is picked. Leave empty to just close.")]
        public string response;
    }

    public bool IsOpen { get; private set; }

    private readonly List<Button> _spawnedChoices = new List<Button>();
    private string[] _lines;
    private Choice[] _choices;
    private int _lineIndex;
    private string _speaker;

    private ThirdPersonController _playerController;
    private CursorLockMode _prevLock;
    private bool _prevCursorVisible;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        if (choiceButtonTemplate != null)
            choiceButtonTemplate.gameObject.SetActive(false);

        if (continueButton != null)
            continueButton.onClick.AddListener(Advance);

        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Opens the dialogue with sequential lines followed by choices.</summary>
    public void StartDialogue(string speaker, string[] lines, Choice[] choices)
    {
        _speaker = speaker;
        _lines = lines ?? Array.Empty<string>();
        _choices = choices ?? Array.Empty<Choice>();
        _lineIndex = 0;

        IsOpen = true;
        if (panelRoot != null) panelRoot.SetActive(true);
        if (nameLabel != null) nameLabel.text = _speaker;

        FreezePlayer(true);

        // Unlock cursor so the player can click choices.
        _prevLock = Cursor.lockState;
        _prevCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        ShowCurrentLine();
    }

    private void ShowCurrentLine()
    {
        ClearChoices();

        if (_lines.Length == 0)
        {
            ShowChoicesOrClose();
            return;
        }

        if (lineLabel != null)
            lineLabel.text = _lines[_lineIndex];

        bool lastLine = _lineIndex >= _lines.Length - 1;
        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(true);
            if (continueButtonLabel != null)
                continueButtonLabel.text = lastLine && _choices.Length == 0 ? "Close" : "Continue";
        }
    }

    /// <summary>Advances to the next line, or to the choices/close at the end.</summary>
    public void Advance()
    {
        if (_lineIndex < _lines.Length - 1)
        {
            _lineIndex++;
            ShowCurrentLine();
        }
        else
        {
            ShowChoicesOrClose();
        }
    }

    private void ShowChoicesOrClose()
    {
        if (_choices.Length == 0)
        {
            Close();
            return;
        }

        if (continueButton != null)
            continueButton.gameObject.SetActive(false);

        if (lineLabel != null)
            lineLabel.text = "";

        BuildChoiceButtons();
    }

    private void BuildChoiceButtons()
    {
        ClearChoices();
        if (choiceButtonTemplate == null || choicesContainer == null)
        {
            Close();
            return;
        }

        for (int i = 0; i < _choices.Length; i++)
        {
            Choice choice = _choices[i];
            Button btn = Instantiate(choiceButtonTemplate, choicesContainer);
            btn.gameObject.SetActive(true);
            var label = btn.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = choice.choiceText;

            Choice captured = choice; // capture for the closure
            btn.onClick.AddListener(() => OnChoiceSelected(captured));
            _spawnedChoices.Add(btn);
        }
    }

    private void OnChoiceSelected(Choice choice)
    {
        if (!string.IsNullOrEmpty(choice.response))
        {
            // Show the response as a single closing line.
            _lines = new[] { choice.response };
            _choices = Array.Empty<Choice>();
            _lineIndex = 0;
            ShowCurrentLine();
        }
        else
        {
            Close();
        }
    }

    private void ClearChoices()
    {
        for (int i = 0; i < _spawnedChoices.Count; i++)
            if (_spawnedChoices[i] != null)
                Destroy(_spawnedChoices[i].gameObject);
        _spawnedChoices.Clear();
    }

    /// <summary>Closes the dialogue and restores player control + cursor.</summary>
    public void Close()
    {
        ClearChoices();
        Hide();
        IsOpen = false;

        FreezePlayer(false);

        Cursor.lockState = _prevLock;
        Cursor.visible = _prevCursorVisible;
    }

    private void Hide()
    {
        if (panelRoot != null)
            panelRoot.SetActive(false);
    }

    private void FreezePlayer(bool frozen)
    {
        if (_playerController == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                _playerController = player.GetComponent<ThirdPersonController>();
        }
        if (_playerController != null)
            _playerController.SetMovementFrozen(frozen);
    }

    // Runtime binding helper used by the scene builder.
    public void Bind(GameObject root, TMP_Text name, TMP_Text line, Button cont, TMP_Text contLabel, RectTransform choices, Button template)
    {
        panelRoot = root;
        nameLabel = name;
        lineLabel = line;
        continueButton = cont;
        continueButtonLabel = contLabel;
        choicesContainer = choices;
        choiceButtonTemplate = template;

        if (choiceButtonTemplate != null)
            choiceButtonTemplate.gameObject.SetActive(false);
        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(Advance);
            continueButton.onClick.AddListener(Advance);
        }
        Hide();
    }
}
