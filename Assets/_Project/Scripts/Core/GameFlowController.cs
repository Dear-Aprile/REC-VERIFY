using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
        private const string PrefSensitivity = "RecVerify_MouseSensitivity";
        private const string PrefFov = "RecVerify_NormalFov";
        private const string PrefHeadBob = "RecVerify_HeadBob";

        [Header("매니저 & 플레이어/VFX 연결")]
        [SerializeField] private ShiftManager shiftManager;
        [SerializeField] private SurveyTerminal surveyTerminal;
        [SerializeField] private HorrorAudioManager audioManager;
        [SerializeField] private OfficeViewController officeViewController;
        [SerializeField] private Volume globalVolume;
        [SerializeField] private FirstPersonBodycamController bodycamController;
        [SerializeField] private CamcorderController camcorderController;
        [SerializeField] private BodycamFlashController flashController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private BodycamGlitchController glitchController;
        [SerializeField] private LightStrobeController observationLightStrobe;
        [SerializeField] private GameObject crosshairDot;

        [Header("타이틀 화면 UI (Title_Panel)")]
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private Button startButton;
        [SerializeField] private Button titleQuitButton;

        [Header("일시정지 2단 탭 UI (Pause_Panel)")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private CanvasGroup pauseCanvasGroup;
        [SerializeField] private RectTransform pauseWindowRect;
        [SerializeField] private Button tabSettingsButton;
        [SerializeField] private Button tabControlsButton;
        [SerializeField] private GameObject settingsTabContent;
        [SerializeField] private GameObject controlsTabContent;
        [SerializeField] private Color tabNormalColor = new Color(0.10f, 0.13f, 0.17f, 1f);
        [SerializeField] private Color tabActiveColor = new Color(0.20f, 0.35f, 0.52f, 1f);

        [Header("일시정지 설정 컨트롤 & 수치 라벨")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TextMeshProUGUI volumeValueText;
        [SerializeField] private Slider flashSlider;
        [SerializeField] private TextMeshProUGUI flashValueText;
        [SerializeField] private Slider noiseSlider;
        [SerializeField] private TextMeshProUGUI noiseValueText;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TextMeshProUGUI sensitivityValueText;
        [SerializeField] private Slider fovSlider;
        [SerializeField] private TextMeshProUGUI fovValueText;
        [SerializeField] private Toggle headBobToggle;

        [Header("일시정지 액션 버튼")]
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

        private DepthOfField _depthOfField;
        private float _pauseAnimProgress;

        private void Awake()
        {
            if (officeViewController == null)
                officeViewController = FindFirstObjectByType<OfficeViewController>();

            if (globalVolume != null && globalVolume.profile != null)
            {
                globalVolume.profile.TryGet(out _depthOfField);
            }

            // 버튼 이벤트 연결
            if (startButton != null) startButton.onClick.AddListener(StartGame);
            if (titleQuitButton != null) titleQuitButton.onClick.AddListener(QuitGame);

            if (resumeButton != null) resumeButton.onClick.AddListener(ResumeGame);
            if (restartButton != null) restartButton.onClick.AddListener(RestartGame);
            if (pauseQuitButton != null) pauseQuitButton.onClick.AddListener(QuitGame);

            if (tabSettingsButton != null) tabSettingsButton.onClick.AddListener(() => SelectPauseTab(showSettings: true));
            if (tabControlsButton != null) tabControlsButton.onClick.AddListener(() => SelectPauseTab(showSettings: false));

            if (endingRestartButton != null) endingRestartButton.onClick.AddListener(RestartGame);
            if (endingQuitButton != null) endingQuitButton.onClick.AddListener(QuitGame);

            // 설정 슬라이더 & 토글 이벤트 연결
            if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            if (flashSlider != null) flashSlider.onValueChanged.AddListener(OnFlashChanged);
            if (noiseSlider != null) noiseSlider.onValueChanged.AddListener(OnNoiseChanged);
            if (sensitivitySlider != null) sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            if (fovSlider != null) fovSlider.onValueChanged.AddListener(OnFovChanged);
            if (headBobToggle != null) headBobToggle.onValueChanged.AddListener(OnHeadBobChanged);

            SetPlayerControlsActive(false);
        }

        private void OnEnable()
        {
            if (shiftManager != null)
                shiftManager.OnAllShiftsCompleted += HandleAllShiftsCompleted;
        }

        private void OnDisable()
        {
            if (shiftManager != null)
                shiftManager.OnAllShiftsCompleted -= HandleAllShiftsCompleted;

            // Play 종료 시 블러가 에디터에 남지 않도록 원복
            SetPauseBlur(false);
        }

        private void Start()
        {
            LoadAndApplySettings();
            SelectPauseTab(showSettings: true, playSound: false);
            EnterTitleState();
        }

        private void Update()
        {
            // Time.timeScale = 0 상태에서도 unscaledDeltaTime으로 부드러운 UI 열림 연출
            if (CurrentState == GameState.Paused && _pauseAnimProgress < 1f)
            {
                _pauseAnimProgress = Mathf.MoveTowards(_pauseAnimProgress, 1f, Time.unscaledDeltaTime * 6.5f);
                float ease = 1f - Mathf.Pow(1f - _pauseAnimProgress, 3f);

                if (pauseCanvasGroup != null) pauseCanvasGroup.alpha = ease;
                if (pauseWindowRect != null)
                {
                    float s = Mathf.Lerp(0.95f, 1f, ease);
                    pauseWindowRect.localScale = new Vector3(s, s, 1f);
                }
            }

            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
                return;

            if (CurrentState == GameState.Playing)
            {
                if (surveyTerminal != null && surveyTerminal.IsOpen)
                {
                    if (!surveyTerminal.IsVerifying)
                        surveyTerminal.CloseTerminal();
                    return;
                }

                PauseGame();
            }
            else if (CurrentState == GameState.Paused)
            {
                ResumeGame();
            }
        }

        private void SelectPauseTab(bool showSettings, bool playSound = true)
        {
            if (settingsTabContent != null) settingsTabContent.SetActive(showSettings);
            if (controlsTabContent != null) controlsTabContent.SetActive(!showSettings);

            SetTabHighlight(tabSettingsButton, showSettings);
            SetTabHighlight(tabControlsButton, !showSettings);

            if (playSound)
                HorrorAudioManager.Instance?.PlayTerminalBeep(1.1f);
        }

        private void SetTabHighlight(Button btn, bool active)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null) img.color = active ? tabActiveColor : tabNormalColor;
        }

        private void EnterTitleState()
        {
            CurrentState = GameState.Title;
            Time.timeScale = 1f;
            SetPauseBlur(false);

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
            SetPauseBlur(false);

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

            shiftManager?.PlayCurrentDayBriefingCard();
        }

        public void PauseGame()
        {
            CurrentState = GameState.Paused;
            Time.timeScale = 0f;
            SetPauseBlur(true);

            _pauseAnimProgress = 0f;
            if (pauseCanvasGroup != null) pauseCanvasGroup.alpha = 0f;
            if (pauseWindowRect != null) pauseWindowRect.localScale = new Vector3(0.95f, 0.95f, 1f);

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
            SetPauseBlur(false);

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
            SetPauseBlur(false);
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitGame()
        {
            PlayerPrefs.Save();
            SetPauseBlur(false);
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
            SetPauseBlur(true);

            if (titlePanel != null) titlePanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (endingPanel != null) endingPanel.SetActive(true);
            if (crosshairDot != null) crosshairDot.SetActive(false);

            if (officeViewController != null) officeViewController.SetGameplayActive(false);
            else SetPlayerControlsActive(false);
            UnlockCursor();

            int truth = surveyTerminal != null ? surveyTerminal.TruthCount : 0;
            int lie = surveyTerminal != null ? surveyTerminal.LieCount : 0;

            if (endingStatsText != null)
            {
                endingStatsText.text = $"정확한 보고: {truth}건   |   불일치 보고: {lie}건";

                if (endingStatsText != null && DayAnswerLog.Instance != null)
                {
                    endingStatsText.text += $"\n<size=18><color=#8BA4C0>{DayAnswerLog.Instance.BuildObserverSummary()}</color></size>";
                }
            }

            if (lie == 0)
            {
                ApplyEndingText(
                    "기록 보관 완료 // ENDING A",
                    new Color(0.35f, 1f, 0.6f, 1f),
                    "검증된 관측자",
                    "모든 근무 일차의 바디캠 기록이 보고서와 완벽히 일치했습니다.\n시설 관리 본부에서 교대 퇴근을 승인했습니다."
                );
            }
            else if (lie <= 2)
            {
                ApplyEndingText(
                    "기록 보류 // ENDING B",
                    new Color(1f, 0.67f, 0.27f, 1f),
                    "오염된 로그",
                    "제출한 보고서와 바디캠 영상 사이에 불일치가 감지되었습니다.\n귀하의 기록은 내부 정밀 조사를 위해 격리되었습니다."
                );
                glitchController?.TriggerGlitchBurst(duration: 0.9f, glitchPeak: 0.65f, noisePeak: 0.45f);
            }
            else
            {
                ApplyEndingText(
                    "프로토콜 위반 // ENDING C",
                    new Color(1f, 0.25f, 0.25f, 1f),
                    "말소된 목격자",
                    "반복된 허위 보고로 관측 프로토콜이 무효화되었습니다.\n관측실 격리문이 봉쇄되었습니다. 바디캠 송출을 영구 보관합니다."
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
            float sens = PlayerPrefs.GetFloat(PrefSensitivity, 0.15f);
            float fov = PlayerPrefs.GetFloat(PrefFov, 70f);
            bool headBob = PlayerPrefs.GetInt(PrefHeadBob, 1) == 1;

            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(vol);
            if (flashSlider != null) flashSlider.SetValueWithoutNotify(flash);
            if (noiseSlider != null) noiseSlider.SetValueWithoutNotify(noise);
            if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(sens);
            if (fovSlider != null) fovSlider.SetValueWithoutNotify(fov);
            if (headBobToggle != null) headBobToggle.SetIsOnWithoutNotify(headBob);

            ApplyVolume(vol);
            ApplyFlash(flash);
            ApplyNoise(noise);
            ApplySensitivity(sens);
            ApplyFov(fov);
            ApplyHeadBob(headBob);
        }

        private void OnVolumeChanged(float v) { ApplyVolume(v); PlayerPrefs.SetFloat(PrefVolume, v); }
        private void OnFlashChanged(float v) { ApplyFlash(v); PlayerPrefs.SetFloat(PrefFlash, v); }
        private void OnNoiseChanged(float v) { ApplyNoise(v); PlayerPrefs.SetFloat(PrefNoise, v); }
        private void OnSensitivityChanged(float v) { ApplySensitivity(v); PlayerPrefs.SetFloat(PrefSensitivity, v); }
        private void OnFovChanged(float v) { ApplyFov(v); PlayerPrefs.SetFloat(PrefFov, v); }
        private void OnHeadBobChanged(bool on) { ApplyHeadBob(on); PlayerPrefs.SetInt(PrefHeadBob, on ? 1 : 0); }

        private void ApplyVolume(float v)
        {
            audioManager?.SetMasterVolume(v);
            if (volumeValueText != null) volumeValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
        }

        private void ApplyFlash(float v)
        {
            flashController?.SetFlashIntensityMultiplier(v);
            if (flashValueText != null) flashValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
        }

        private void ApplyNoise(float v)
        {
            glitchController?.SetNoiseStrengthMultiplier(v);
            if (noiseValueText != null) noiseValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
        }

        private void ApplySensitivity(float v)
        {
            bodycamController?.SetMouseSensitivity(v);
            officeViewController?.SetLookSensitivity(v * 0.8f);
            if (sensitivityValueText != null) sensitivityValueText.text = $"{v:F2}";
        }

        private void ApplyFov(float v)
        {
            camcorderController?.SetNormalFov(v);
            if (fovValueText != null) fovValueText.text = $"{Mathf.RoundToInt(v)}°";
        }

        private void ApplyHeadBob(bool on)
        {
            bodycamController?.SetHeadBobEnabled(on);
        }

        private void SetPauseBlur(bool active)
        {
            if (_depthOfField != null)
            {
                _depthOfField.active = active;
            }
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