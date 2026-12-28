using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using RecVerify.Audio;
using RecVerify.Player;
using RecVerify.Survey;
using RecVerify.VFX;

namespace RecVerify.Core
{
    public enum GameState
    {
        Title,
        Playing,
        Paused,
        Ending
    }

    public class GameFlowController : MonoBehaviour
    {
        private const string PrefVolume = "RecVerify_MasterVolume";
        private const string PrefFlash = "RecVerify_FlashMultiplier";
        private const string PrefNoise = "RecVerify_NoiseMultiplier";

        [Header("매니저 & 플레이어/VFX 연결")]
        [SerializeField] private ShiftManager shiftManager;
        [SerializeField] private SurveyTerminal surveyTerminal;
        [SerializeField] private HorrorAudioManager audioManager;
        [SerializeField] private FirstPersonBodycamController bodycamController;
        [SerializeField] private CamcorderController camcorderController;
        [SerializeField] private BodycamFlashController flashController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private BodycamGlitchController glitchController;
        [SerializeField] private LightStrobeController observationLightStrobe;
        [SerializeField] private GameObject crosshairDot;
        [SerializeField] private OfficeViewController officeViewController;

        [Header("타이틀 화면 UI (Title_Panel)")]
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private Button startButton;
        [SerializeField] private Button titleQuitButton;

        [Header("일시정지 & 설정 UI (Pause_Panel)")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Slider flashSlider;
        [SerializeField] private Slider noiseSlider;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button pauseQuitButton;

        [Header("엔딩 화면 UI (Ending_Panel)")]
        [SerializeField] private GameObject endingPanel;
        [SerializeField] private TextMeshProUGUI endingTagText;
        [SerializeField] private TextMeshProUGUI endingTitleText;
        [SerializeField] private TextMeshProUGUI endingStatsText;
        [SerializeField] private TextMeshProUGUI endingDescText;
        [SerializeField] private Button endingRestartButton;
        [SerializeField] private Button endingQuitButton;

        public GameState CurrentState { get; private set; } = GameState.Title;

        private void Awake()
        {
            // 버튼 클릭 이벤트 자동 연결
            if (startButton != null) startButton.onClick.AddListener(StartGame);
            if (titleQuitButton != null) titleQuitButton.onClick.AddListener(QuitGame);

            if (resumeButton != null) resumeButton.onClick.AddListener(ResumeGame);
            if (restartButton != null) restartButton.onClick.AddListener(RestartGame);
            if (pauseQuitButton != null) pauseQuitButton.onClick.AddListener(QuitGame);

            if (endingRestartButton != null) endingRestartButton.onClick.AddListener(RestartGame);
            if (endingQuitButton != null) endingQuitButton.onClick.AddListener(QuitGame);

            // 설정 슬라이더 이벤트 연결
            if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            if (flashSlider != null) flashSlider.onValueChanged.AddListener(OnFlashChanged);
            if (noiseSlider != null) noiseSlider.onValueChanged.AddListener(OnNoiseChanged);

            // Awake 시점에 바로 플레이어 조작을 잠가 FirstPersonBodycamController.Start()의 커서 잠금 방지
            SetPlayerControlsActive(false);
        }

        private void OnEnable()
        {
            if (shiftManager != null)
            {
                shiftManager.OnAllShiftsCompleted += HandleAllShiftsCompleted;
            }
        }

        private void OnDisable()
        {
            if (shiftManager != null)
            {
                shiftManager.OnAllShiftsCompleted -= HandleAllShiftsCompleted;
            }
        }

        private void Start()
        {
            LoadAndApplySettings();
            EnterTitleState();
        }

        private void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
                return;

            if (CurrentState == GameState.Playing)
            {
                // 설문 단말기가 열려 있을 때는 ESC로 단말기부터 자연스럽게 닫기
                if (surveyTerminal != null && surveyTerminal.IsOpen)
                {
                    if (!surveyTerminal.IsVerifying)
                    {
                        surveyTerminal.CloseTerminal();
                    }
                    return;
                }

                PauseGame();
            }
            else if (CurrentState == GameState.Paused)
            {
                ResumeGame();
            }
        }

        private void EnterTitleState()
        {
            CurrentState = GameState.Title;
            Time.timeScale = 1f;

            if (titlePanel != null) titlePanel.SetActive(true);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (endingPanel != null) endingPanel.SetActive(false);
            if (crosshairDot != null) crosshairDot.SetActive(false);

            if (officeViewController != null) officeViewController.SetGameplayActive(false);
            else SetPlayerControlsActive(false);
            UnlockCursor();
        }

        public void StartGame()
        {
            if (CurrentState != GameState.Title) return;

            HorrorAudioManager.Instance?.PlayTerminalBeep(1.05f);

            CurrentState = GameState.Playing;
            Time.timeScale = 1f;

            if (titlePanel != null) titlePanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (endingPanel != null) endingPanel.SetActive(false);

            if (officeViewController != null)
            {
                officeViewController.SetGameplayActive(true);
            }
            else
            {
                if (crosshairDot != null) crosshairDot.SetActive(true);
                SetPlayerControlsActive(true);
                LockCursor();
            }
        }

        public void PauseGame()
        {
            CurrentState = GameState.Paused;
            Time.timeScale = 0f;

            if (pausePanel != null) pausePanel.SetActive(true);
            if (crosshairDot != null) crosshairDot.SetActive(false);

            if (officeViewController != null) officeViewController.SetGameplayActive(false);
            else SetPlayerControlsActive(false);
            UnlockCursor();
        }

        public void ResumeGame()
        {
            PlayerPrefs.Save();

            CurrentState = GameState.Playing;
            Time.timeScale = 1f;

            if (pausePanel != null) pausePanel.SetActive(false);

            if (officeViewController != null)
            {
                officeViewController.SetGameplayActive(true);
            }
            else
            {
                if (crosshairDot != null) crosshairDot.SetActive(true);
                SetPlayerControlsActive(true);
                LockCursor();
            }
        }

        public void RestartGame()
        {
            PlayerPrefs.Save();
            Time.timeScale = 1f; // 재시작 전 반드시 timeScale 복원!
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitGame()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleAllShiftsCompleted()
        {
            CurrentState = GameState.Ending;
            Time.timeScale = 1f;

            if (titlePanel != null) titlePanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (endingPanel != null) endingPanel.SetActive(true);
            if (crosshairDot != null) crosshairDot.SetActive(false);

            if (officeViewController != null) officeViewController.SetGameplayActive(false); else SetPlayerControlsActive(false);
            UnlockCursor();

            int truth = surveyTerminal != null ? surveyTerminal.TruthCount : 0;
            int lie = surveyTerminal != null ? surveyTerminal.LieCount : 0;

            if (endingStatsText != null)
            {
                endingStatsText.text = $"TRUTH REPORTS: {truth}   |   DISCREPANCIES: {lie}";
            }

            if (lie == 0)
            {
                ApplyEndingText(
                    "RECORD ARCHIVED // ENDING A",
                    new Color(0.35f, 1f, 0.6f, 1f),
                    "VERIFIED RECORD",
                    "All five shifts matched your bodycam log without discrepancy.\nFacility oversight has approved your relief rotation."
                );
            }
            else if (lie <= 2)
            {
                ApplyEndingText(
                    "RECORD FLAGGED // ENDING B",
                    new Color(1f, 0.67f, 0.27f, 1f),
                    "CORRUPTED LOG",
                    "Signal discrepancies were detected in your submitted reports.\nYour footage has been quarantined for internal review."
                );
                glitchController?.TriggerGlitchBurst(duration: 0.9f, glitchPeak: 0.65f, noisePeak: 0.45f);
            }
            else
            {
                ApplyEndingText(
                    "CRITICAL BREACH // ENDING C",
                    new Color(1f, 0.25f, 0.25f, 1f),
                    "TERMINATED WITNESS",
                    "Repeated falsifications invalidated the observation protocol.\nContainment doors sealed. Bodycam feed archived indefinitely."
                );
                glitchController?.TriggerGlitchBurst(duration: 2.2f, glitchPeak: 0.98f, noisePeak: 0.72f);
                observationLightStrobe?.TriggerStrobe(duration: 6.0f);
            }
        }

        private void ApplyEndingText(string tag, Color tagColor, string title, string desc)
        {
            if (endingTagText != null)
            {
                endingTagText.text = tag;
                endingTagText.color = tagColor;
            }
            if (endingTitleText != null) endingTitleText.text = title;
            if (endingDescText != null) endingDescText.text = desc;
        }

        private void LoadAndApplySettings()
        {
            float vol = PlayerPrefs.GetFloat(PrefVolume, 0.85f);
            float flash = PlayerPrefs.GetFloat(PrefFlash, 1.0f);
            float noise = PlayerPrefs.GetFloat(PrefNoise, 1.0f);

            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(vol);
            if (flashSlider != null) flashSlider.SetValueWithoutNotify(flash);
            if (noiseSlider != null) noiseSlider.SetValueWithoutNotify(noise);

            audioManager?.SetMasterVolume(vol);
            flashController?.SetFlashIntensityMultiplier(flash);
            glitchController?.SetNoiseStrengthMultiplier(noise);
        }

        private void OnVolumeChanged(float value)
        {
            audioManager?.SetMasterVolume(value);
            PlayerPrefs.SetFloat(PrefVolume, value);
        }

        private void OnFlashChanged(float value)
        {
            flashController?.SetFlashIntensityMultiplier(value);
            PlayerPrefs.SetFloat(PrefFlash, value);
        }

        private void OnNoiseChanged(float value)
        {
            glitchController?.SetNoiseStrengthMultiplier(value);
            PlayerPrefs.SetFloat(PrefNoise, value);
        }

        private void SetPlayerControlsActive(bool active)
        {
            if (bodycamController != null) bodycamController.enabled = active;
            if (camcorderController != null) camcorderController.enabled = active;
            if (flashController != null) flashController.enabled = active;
            if (playerInteractor != null) playerInteractor.enabled = active;
        }

        private void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}