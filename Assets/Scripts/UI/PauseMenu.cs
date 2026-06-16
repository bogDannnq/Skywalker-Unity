using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// PHASE 6 — Pause Menu.
///
/// Toggles a pause panel with the "Cancel" action (Esc / gamepad Start) and the
/// Escape key as a fallback. While paused the game is frozen via
/// <see cref="Time.timeScale"/> = 0 and the cursor is unlocked so the player can
/// click the menu buttons:
///   * Resume — unpause.
///   * Save   — write the JSON save via <see cref="SaveManager"/>.
///   * Load   — restore from the JSON save.
///   * Quit   — exit play mode (editor) or quit the application (build).
///
/// A status line shows feedback (e.g. "Game Saved").
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button saveButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private TMP_Text statusLabel;

    [Header("Behaviour")]
    [Tooltip("Also unlock/lock the cursor when pausing/resuming.")]
    [SerializeField] private bool manageCursor = true;

    public bool IsPaused { get; private set; }

    private InputAction _cancelAction;
    private CursorLockMode _prevLock;
    private bool _prevCursorVisible;

    private void Start()
    {
        var actions = InputSystem.actions;
        if (actions != null)
            _cancelAction = actions.FindAction("Cancel");

        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (saveButton != null) saveButton.onClick.AddListener(OnSaveClicked);
        if (loadButton != null) loadButton.onClick.AddListener(OnLoadClicked);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);

        if (panelRoot != null) panelRoot.SetActive(false);
        IsPaused = false;
    }

    private void Update()
    {
        bool togglePressed =
            (_cancelAction != null && _cancelAction.WasPressedThisFrame()) ||
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);

        if (togglePressed)
            Toggle();
    }

    public void Toggle()
    {
        if (IsPaused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;

        Time.timeScale = 0f;

        if (panelRoot != null) panelRoot.SetActive(true);
        SetStatus(string.Empty);
        UpdateLoadButtonState();

        if (manageCursor)
        {
            _prevLock = Cursor.lockState;
            _prevCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;

        Time.timeScale = 1f;

        if (panelRoot != null) panelRoot.SetActive(false);

        if (manageCursor)
        {
            Cursor.lockState = _prevLock;
            Cursor.visible = _prevCursorVisible;
        }
    }

    private void OnSaveClicked()
    {
        bool ok = SaveManager.Instance != null && SaveManager.Instance.Save();
        SetStatus(ok ? "Game Saved." : "Save failed.");
        UpdateLoadButtonState();
    }

    private void OnLoadClicked()
    {
        if (SaveManager.Instance == null || !SaveManager.Instance.HasSave())
        {
            SetStatus("No save found.");
            return;
        }

        bool ok = SaveManager.Instance.Load();
        SetStatus(ok ? "Game Loaded." : "Load failed.");
    }

    private void OnQuitClicked()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void UpdateLoadButtonState()
    {
        if (loadButton != null)
            loadButton.interactable = SaveManager.Instance != null && SaveManager.Instance.HasSave();
    }

    private void SetStatus(string message)
    {
        if (statusLabel != null)
            statusLabel.text = message;
    }

    private void OnDisable()
    {
        // Safety: never leave the game frozen if this object is disabled.
        if (IsPaused)
            Time.timeScale = 1f;
    }
}
