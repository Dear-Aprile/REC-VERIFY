using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using RecVerify.Audio;
using RecVerify.Survey;
using RecVerify.VFX;

namespace RecVerify.Player
{
    public enum OfficeViewMode
    {
        FieldRoam,
        DeskHub,
        SurveyMonitor,
        CCTVMonitor,
        LookBehind
    }

    public class OfficeViewController : MonoBehaviour
    {
        [Header("플레이어 & 기존 컨트롤러 연결 (Player 오브젝트)")]
        [SerializeField] private Transform playerRoot;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Light bodycamLight;
        [SerializeField] private FirstPersonBodycamController bodycamController;
        [SerializeField] private CamcorderController camcorderController;
        [SerializeField] private BodycamFlashController flashController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private SurveyTerminal surveyTerminal;

        [Header("관리실 시점 기준점 (Office_ViewAnchors 하위)")]
        [SerializeField] private Transform deskHubAnchor;
        [SerializeField] private Transform surveyAnchor;
        [SerializeField] private Transform cctvAnchor;
        [SerializeField] private Transform lookBehindAnchor;
        [SerializeField] private Transform deskStandPoint;

        [Header("카메라 전환 & 미세 시선(Parallax) 설정")]
        [SerializeField] private float transitionDuration = 0.42f;
        [SerializeField] private float deskParallaxYaw = 6f;
        [SerializeField] private float deskParallaxPitch = 4f;
        [SerializeField] private float behindParallaxYaw = 28f;
        [SerializeField] private float behindParallaxPitch = 10f;
        [SerializeField] private float monitorParallax = 1.5f;
        [SerializeField] private float parallaxSmooth = 8f;

        [Header("이동 잠금 상태 (공포 이벤트 시 코드로 잠금)")]
        [SerializeField] private bool isRoamLocked = false;
        [SerializeField] private string roamLockReason = "LOCKED";

        [Header("하단 관리실 독바 UI 연결 (OfficeDock_Panel)")]
        [SerializeField] private GameObject dockPanel;
        [SerializeField] private Button deskButton;
        [SerializeField] private Button surveyButton;
        [SerializeField] private Button cctvButton;
        [SerializeField] private Button behindButton;
        [SerializeField] private Button moveButton;
        [SerializeField] private TextMeshProUGUI moveButtonLabel;

        [Header("착석 중 숨길 기존 HUD 요소")]
        [SerializeField] private GameObject crosshairDot;
        [SerializeField] private GameObject promptTextObject;
        [SerializeField] private GameObject waveformGroup;

        [Header("독바 버튼 색상")]
        [SerializeField] private Color normalBtnColor = new Color(0.08f, 0.11f, 0.15f, 0.90f);
        [SerializeField] private Color activeBtnColor = new Color(0.22f, 0.38f, 0.56f, 0.95f);
        [SerializeField] private Color lockedBtnColor = new Color(0.32f, 0.11f, 0.11f, 0.90f);

        public OfficeViewMode CurrentMode { get; private set; } = OfficeViewMode.DeskHub;
        public bool IsRoamLocked => isRoamLocked;
        public bool IsSeated => CurrentMode != OfficeViewMode.FieldRoam;
        public bool IsInFieldRoam => CurrentMode == OfficeViewMode.FieldRoam;

        private Vector3 _originalPivotLocalPos;
        private Quaternion _originalPivotLocalRot;
        private bool _savedBodycamLightOn;
        private bool _isGameplayActive = false;

        private bool _isTransitioning;
        private float _transitionTimer;
        private Vector3 _startPos;
        private Quaternion _startRot;
        private Transform _targetAnchor;
        private Quaternion _currentParallaxRot = Quaternion.identity;

        private void Awake()
        {
            if (cameraPivot != null)
            {
                _originalPivotLocalPos = cameraPivot.localPosition;
                _originalPivotLocalRot = cameraPivot.localRotation;
            }
            else
            {
                _originalPivotLocalPos = new Vector3(0f, 1.65f, 0f);
                _originalPivotLocalRot = Quaternion.identity;
            }

            // Awake 시점에 이동 스크립트를 먼저 꺼두어 Start()에서 커서가 잠기는 현상 방지
            if (bodycamController != null) bodycamController.enabled = false;
            if (camcorderController != null) camcorderController.enabled = false;
            if (flashController != null) flashController.enabled = false;
            if (playerInteractor != null) playerInteractor.enabled = false;

            if (deskButton != null) deskButton.onClick.AddListener(() => SwitchToView(OfficeViewMode.DeskHub));
            if (surveyButton != null) surveyButton.onClick.AddListener(() => SwitchToView(OfficeViewMode.SurveyMonitor));
            if (cctvButton != null) cctvButton.onClick.AddListener(() => SwitchToView(OfficeViewMode.CCTVMonitor));
            if (behindButton != null) behindButton.onClick.AddListener(() => SwitchToView(OfficeViewMode.LookBehind));
            if (moveButton != null) moveButton.onClick.AddListener(() => SwitchToView(OfficeViewMode.FieldRoam));
        }

        private void Start()
        {
            _savedBodycamLightOn = bodycamLight != null && bodycamLight.enabled;
            CurrentMode = OfficeViewMode.DeskHub;

            // 타이틀 화면 뒤로 책상·12fps CCTV가 살아 있는 라이브 배경이 보이도록 시점만 먼저 맞춤
            if (cameraPivot != null && deskHubAnchor != null)
            {
                cameraPivot.SetPositionAndRotation(deskHubAnchor.position, deskHubAnchor.rotation);
            }
            if (bodycamLight != null) bodycamLight.enabled = false;
            if (dockPanel != null) dockPanel.SetActive(false);
        }

        private void Update()
        {
            if (!_isGameplayActive || !IsSeated) return;

            HandleSeatedShortcuts();
            UpdateCameraGlideAndParallax();
        }

        public void SwitchToView(OfficeViewMode targetMode, bool instant = false)
        {
            if (targetMode == CurrentMode) return;

            // 설문 검증(VERIFYING...) 도중에는 다른 시점으로 이탈 방지
            if (surveyTerminal != null && surveyTerminal.IsVerifying) return;

            // 공포 이벤트로 이동이 잠긴 상태라면 철문 잠김음 재생 후 차단
            if (targetMode == OfficeViewMode.FieldRoam && isRoamLocked)
            {
                HorrorAudioManager.Instance?.PlayDoorLocked();
                return;
            }

            // 이동하거나 뒤돌아보기 전에 보조등 상태 기억
            if ((CurrentMode == OfficeViewMode.FieldRoam || CurrentMode == OfficeViewMode.LookBehind)
                && bodycamLight != null)
            {
                _savedBodycamLightOn = bodycamLight.enabled;
            }

            // 설문 모니터에서 벗어날 때 단말기 UI 안전 종료
            if (CurrentMode == OfficeViewMode.SurveyMonitor && surveyTerminal != null)
            {
                surveyTerminal.CloseFromOfficeView();
            }

            if (targetMode == OfficeViewMode.FieldRoam)
            {
                EnterFieldRoam();
            }
            else
            {
                ApplySeatedState(targetMode, instant);
            }
        }

        /// <summary>
        /// 공포 연출 이벤트 중 일시적으로 [이동하기]를 잠그거나 해제할 때 호출
        /// </summary>
        public void SetRoamLocked(bool locked, string reason = "LOCKED")
        {
            isRoamLocked = locked;
            roamLockReason = string.IsNullOrEmpty(reason) ? "LOCKED" : reason;
            RefreshDockUI();
        }
        public void SetGameplayActive(bool active)
        {
            _isGameplayActive = active;

            if (!active)
            {
                if (bodycamController != null) bodycamController.enabled = false;
                if (camcorderController != null) camcorderController.enabled = false;
                if (flashController != null) flashController.enabled = false;
                if (playerInteractor != null) playerInteractor.enabled = false;
                if (dockPanel != null) dockPanel.SetActive(false);
                if (crosshairDot != null) crosshairDot.SetActive(false);
                if (promptTextObject != null) promptTextObject.SetActive(false);
                return;
            }

            if (IsInFieldRoam)
            {
                if (bodycamController != null) bodycamController.enabled = true;
                if (camcorderController != null) camcorderController.enabled = true;
                if (flashController != null) flashController.enabled = true;
                if (playerInteractor != null) playerInteractor.enabled = true;
                if (dockPanel != null) dockPanel.SetActive(false);
                if (crosshairDot != null) crosshairDot.SetActive(true);
                if (waveformGroup != null) waveformGroup.SetActive(true);

                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                ApplySeatedState(CurrentMode, instant: true);
            }
        }

        private void EnterFieldRoam()
        {
            CurrentMode = OfficeViewMode.FieldRoam;
            _isTransitioning = false;
            _targetAnchor = null;
            _currentParallaxRot = Quaternion.identity;

            if (playerRoot != null && deskStandPoint != null)
            {
                if (characterController != null) characterController.enabled = false;
                playerRoot.SetPositionAndRotation(
                    deskStandPoint.position,
                    Quaternion.Euler(0f, deskStandPoint.eulerAngles.y, 0f)
                );
                if (characterController != null) characterController.enabled = true;
            }

            if (cameraPivot != null)
            {
                cameraPivot.localPosition = _originalPivotLocalPos;
                cameraPivot.localRotation = _originalPivotLocalRot;
            }

            if (bodycamLight != null) bodycamLight.enabled = _savedBodycamLightOn;

            if (bodycamController != null) bodycamController.enabled = true;
            if (camcorderController != null) camcorderController.enabled = true;
            if (flashController != null) flashController.enabled = true;
            if (playerInteractor != null) playerInteractor.enabled = true;

            if (dockPanel != null) dockPanel.SetActive(false);
            if (crosshairDot != null) crosshairDot.SetActive(true);
            if (waveformGroup != null) waveformGroup.SetActive(true);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            HorrorAudioManager.Instance?.PlayFootstep(isSprinting: false, isCrouching: false);
        }

        private void ApplySeatedState(OfficeViewMode targetMode, bool instant)
        {
            CurrentMode = targetMode;
            _currentParallaxRot = Quaternion.identity;

            if (bodycamController != null) bodycamController.enabled = false;
            if (camcorderController != null) camcorderController.enabled = false;
            if (playerInteractor != null) playerInteractor.enabled = false;

            // 뒤돌아보기 시점에서는 플래시 사용 허용 (어두운 등 뒤 은신 형체 포착용)
            if (flashController != null)
            {
                flashController.enabled = (targetMode == OfficeViewMode.LookBehind);
            }

            // 모니터 화면이 보조등 빛에 하얗게 날아가지 않도록 정면/CCTV/설문에서는 소등
            if (bodycamLight != null)
            {
                bodycamLight.enabled = (targetMode == OfficeViewMode.LookBehind) && _savedBodycamLightOn;
            }

            if (dockPanel != null) dockPanel.SetActive(true);
            if (crosshairDot != null) crosshairDot.SetActive(false);
            if (promptTextObject != null) promptTextObject.SetActive(false);
            if (waveformGroup != null) waveformGroup.SetActive(false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _targetAnchor = GetAnchorForMode(targetMode);
            if (cameraPivot != null && _targetAnchor != null)
            {
                if (instant)
                {
                    cameraPivot.SetPositionAndRotation(_targetAnchor.position, _targetAnchor.rotation);
                    _isTransitioning = false;
                    OnViewArrived();
                }
                else
                {
                    _startPos = cameraPivot.position;
                    _startRot = cameraPivot.rotation;
                    _transitionTimer = 0f;
                    _isTransitioning = true;
                    HorrorAudioManager.Instance?.PlayTerminalBeep(targetMode == OfficeViewMode.LookBehind ? 0.72f : 1.05f);
                }
            }

            RefreshDockUI();
        }

        private void HandleSeatedShortcuts()
        {
            if (Keyboard.current == null) return;

            if (Keyboard.current.qKey.wasPressedThisFrame) SwitchToView(OfficeViewMode.DeskHub);
            else if (Keyboard.current.digit1Key.wasPressedThisFrame) SwitchToView(OfficeViewMode.SurveyMonitor);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) SwitchToView(OfficeViewMode.CCTVMonitor);
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) SwitchToView(OfficeViewMode.LookBehind);
            else if (Keyboard.current.digit4Key.wasPressedThisFrame) SwitchToView(OfficeViewMode.FieldRoam);

            // 뒤돌아보기 시점에서는 F 키로 보조등 점등/소등 가능
            if (CurrentMode == OfficeViewMode.LookBehind
                && bodycamLight != null
                && Keyboard.current.fKey.wasPressedThisFrame)
            {
                bodycamLight.enabled = !bodycamLight.enabled;
                _savedBodycamLightOn = bodycamLight.enabled;
                HorrorAudioManager.Instance?.PlayFlashlightToggle(bodycamLight.enabled);
            }
        }

        private void UpdateCameraGlideAndParallax()
        {
            if (cameraPivot == null || _targetAnchor == null) return;

            if (_isTransitioning)
            {
                _transitionTimer += Time.deltaTime / Mathf.Max(0.05f, transitionDuration);
                float rawT = Mathf.Clamp01(_transitionTimer);
                // SmoothStep 가감속 곡선 (부드러운 출발과 정지)
                float smoothT = rawT * rawT * (3f - 2f * rawT);

                cameraPivot.position = Vector3.Lerp(_startPos, _targetAnchor.position, smoothT);
                cameraPivot.rotation = Quaternion.Slerp(_startRot, _targetAnchor.rotation, smoothT);

                if (rawT >= 1f)
                {
                    _isTransitioning = false;
                    OnViewArrived();
                }
                return;
            }

            // 전환이 끝난 뒤 마우스 위치에 따라 미세한 고개 움직임(Parallax) 부여
            float maxYaw = monitorParallax;
            float maxPitch = monitorParallax;

            if (CurrentMode == OfficeViewMode.DeskHub)
            {
                maxYaw = deskParallaxYaw;
                maxPitch = deskParallaxPitch;
            }
            else if (CurrentMode == OfficeViewMode.LookBehind)
            {
                maxYaw = behindParallaxYaw;
                maxPitch = behindParallaxPitch;
            }

            Vector2 norm = Vector2.zero;
            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 m = Mouse.current.position.ReadValue();
                norm.x = Mathf.Clamp((m.x / Screen.width) * 2f - 1f, -1f, 1f);
                norm.y = Mathf.Clamp((m.y / Screen.height) * 2f - 1f, -1f, 1f);
            }

            Quaternion targetParallax = Quaternion.Euler(-norm.y * maxPitch, norm.x * maxYaw, 0f);
            float t = 1f - Mathf.Exp(-parallaxSmooth * Time.deltaTime);
            _currentParallaxRot = Quaternion.Slerp(_currentParallaxRot, targetParallax, t);

            cameraPivot.position = _targetAnchor.position;
            cameraPivot.rotation = _targetAnchor.rotation * _currentParallaxRot;
        }

        private void OnViewArrived()
        {
            if (CurrentMode == OfficeViewMode.SurveyMonitor && surveyTerminal != null)
            {
                surveyTerminal.OpenFromOfficeView();
            }
        }

        private Transform GetAnchorForMode(OfficeViewMode mode)
        {
            return mode switch
            {
                OfficeViewMode.DeskHub => deskHubAnchor,
                OfficeViewMode.SurveyMonitor => surveyAnchor,
                OfficeViewMode.CCTVMonitor => cctvAnchor,
                OfficeViewMode.LookBehind => lookBehindAnchor,
                _ => deskHubAnchor
            };
        }

        private void RefreshDockUI()
        {
            SetButtonHighlight(deskButton, CurrentMode == OfficeViewMode.DeskHub, normalBtnColor);
            SetButtonHighlight(surveyButton, CurrentMode == OfficeViewMode.SurveyMonitor, normalBtnColor);
            SetButtonHighlight(cctvButton, CurrentMode == OfficeViewMode.CCTVMonitor, normalBtnColor);
            SetButtonHighlight(behindButton, CurrentMode == OfficeViewMode.LookBehind, normalBtnColor);

            if (moveButton != null)
            {
                moveButton.interactable = !isRoamLocked;
                Image img = moveButton.GetComponent<Image>();
                if (img != null) img.color = isRoamLocked ? lockedBtnColor : normalBtnColor;
            }

            if (moveButtonLabel != null)
            {
                moveButtonLabel.text = isRoamLocked ? $"[4] {roamLockReason}" : "[4] MOVE";
            }
        }

        private void SetButtonHighlight(Button btn, bool isActive, Color inactiveColor)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null) img.color = isActive ? activeBtnColor : inactiveColor;
        }
    }
}