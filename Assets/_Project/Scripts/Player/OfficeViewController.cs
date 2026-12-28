using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using RecVerify.Audio;
using RecVerify.Survey;
using RecVerify.VFX;
using System;
using RecVerify.Core;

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

        [Header("카메라 전환 & 착석 시선 회전 설정")]
        [SerializeField] private float transitionDuration = 0.42f;
        [SerializeField] private float seatedLookSensitivity = 0.12f;
        [SerializeField] private float deskLookYaw = 24f;
        [SerializeField] private float deskLookPitch = 14f;
        [SerializeField] private float behindLookYaw = 50f;
        [SerializeField] private float behindLookPitch = 22f;
        [SerializeField] private float cctvLookYaw = 8f;
        [SerializeField] private float cctvLookPitch = 6f;
        [SerializeField] private float lookSmooth = 12f;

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

        private float _seatedYaw;
        private float _seatedPitch;
        private Quaternion _currentLookRot = Quaternion.identity;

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

            if (cameraPivot != null && deskHubAnchor != null)
            {
                cameraPivot.SetPositionAndRotation(deskHubAnchor.position, deskHubAnchor.rotation);
            }
            if (bodycamLight != null) bodycamLight.enabled = false;
            if (dockPanel != null) dockPanel.SetActive(false);
        }

        private void Update()
        {
            if (!_isGameplayActive) return;

            if (CurrentMode == OfficeViewMode.FieldRoam)
            {
                // 책상 근처(3m 이내)에서 [Q] 키를 누르면 의자 조준 없이도 바로 착석
                if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame
                    && deskStandPoint != null && playerRoot != null
                    && Vector3.Distance(playerRoot.position, deskStandPoint.position) <= 3.0f)
                {
                    SwitchToView(OfficeViewMode.DeskHub);
                }
                return;
            }

            HandleSeatedShortcuts();
            UpdateCameraGlideAndLook();
        }

        public void SwitchToView(OfficeViewMode targetMode, bool instant = false)
        {
            if (targetMode == CurrentMode) return;

            if (surveyTerminal != null && surveyTerminal.IsVerifying) return;

            if (targetMode == OfficeViewMode.FieldRoam && isRoamLocked)
            {
                HorrorAudioManager.Instance?.PlayDoorLocked();
                return;
            }

            if ((CurrentMode == OfficeViewMode.FieldRoam || CurrentMode == OfficeViewMode.LookBehind)
                && bodycamLight != null)
            {
                _savedBodycamLightOn = bodycamLight.enabled;
            }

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

                SetCursorVisible(false);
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
            _seatedYaw = 0f;
            _seatedPitch = 0f;
            _currentLookRot = Quaternion.identity;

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

            SetCursorVisible(false);

            HorrorAudioManager.Instance?.PlayFootstep(isSprinting: false, isCrouching: false);
        }

        private void ApplySeatedState(OfficeViewMode targetMode, bool instant)
        {
            CurrentMode = targetMode;
            if (targetMode == OfficeViewMode.LookBehind)
            {
                DayAnswerLog.Instance?.NotifyLookedBehind();
            }
            _seatedYaw = 0f;
            _seatedPitch = 0f;
            _currentLookRot = Quaternion.identity;

            if (bodycamController != null) bodycamController.enabled = false;
            if (camcorderController != null) camcorderController.enabled = false;
            if (playerInteractor != null) playerInteractor.enabled = false;

            if (flashController != null)
            {
                flashController.enabled = (targetMode == OfficeViewMode.LookBehind);
            }

            if (bodycamLight != null)
            {
                bodycamLight.enabled = (targetMode == OfficeViewMode.LookBehind) && _savedBodycamLightOn;
            }

            if (dockPanel != null) dockPanel.SetActive(true);
            if (crosshairDot != null) crosshairDot.SetActive(false);
            if (promptTextObject != null) promptTextObject.SetActive(false);
            if (waveformGroup != null) waveformGroup.SetActive(false);

            // 설문 모드일 때만 커서 표시, 그 외 착석 시점(책상/CCTV/뒤돌아보기)은 커서 숨김 및 잠금
            SetCursorVisible(targetMode == OfficeViewMode.SurveyMonitor);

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

            if (CurrentMode == OfficeViewMode.LookBehind
                && bodycamLight != null
                && Keyboard.current.fKey.wasPressedThisFrame)
            {
                bodycamLight.enabled = !bodycamLight.enabled;
                _savedBodycamLightOn = bodycamLight.enabled;
                HorrorAudioManager.Instance?.PlayFlashlightToggle(bodycamLight.enabled);
            }
        }

        private void UpdateCameraGlideAndLook()
        {
            if (cameraPivot == null || _targetAnchor == null) return;

            if (_isTransitioning)
            {
                _transitionTimer += Time.deltaTime / Mathf.Max(0.05f, transitionDuration);
                float rawT = Mathf.Clamp01(_transitionTimer);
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

            // 설문 화면에서는 마우스로 버튼을 눌러야 하므로 카메라 회전 고정
            if (CurrentMode == OfficeViewMode.SurveyMonitor)
            {
                cameraPivot.SetPositionAndRotation(_targetAnchor.position, _targetAnchor.rotation);
                return;
            }

            float maxYaw = deskLookYaw;
            float maxPitch = deskLookPitch;

            if (CurrentMode == OfficeViewMode.LookBehind)
            {
                maxYaw = behindLookYaw;
                maxPitch = behindLookPitch;
            }
            else if (CurrentMode == OfficeViewMode.CCTVMonitor)
            {
                maxYaw = cctvLookYaw;
                maxPitch = cctvLookPitch;
            }

            // 커서가 숨겨진 착석 상태에서 마우스 이동량(delta)으로 자연스럽게 고개 회전
            if (Mouse.current != null)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                _seatedYaw = Mathf.Clamp(_seatedYaw + delta.x * seatedLookSensitivity, -maxYaw, maxYaw);
                _seatedPitch = Mathf.Clamp(_seatedPitch - delta.y * seatedLookSensitivity, -maxPitch, maxPitch);
            }

            Quaternion targetLook = Quaternion.Euler(_seatedPitch, _seatedYaw, 0f);
            float t = 1f - Mathf.Exp(-lookSmooth * Time.deltaTime);
            _currentLookRot = Quaternion.Slerp(_currentLookRot, targetLook, t);

            cameraPivot.position = _targetAnchor.position;
            cameraPivot.rotation = _targetAnchor.rotation * _currentLookRot;
        }

        private void OnViewArrived()
        {
            if (CurrentMode == OfficeViewMode.SurveyMonitor && surveyTerminal != null)
            {
                SetCursorVisible(true);
                surveyTerminal.OpenFromOfficeView();
            }
        }

        private void SetCursorVisible(bool visible)
        {
            Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = visible;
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
                moveButtonLabel.text = isRoamLocked ? $"[4] {roamLockReason}" : "[4] 이동하기";
            }
        }

        private void SetButtonHighlight(Button btn, bool isActive, Color inactiveColor)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null) img.color = isActive ? activeBtnColor : inactiveColor;
        }
        public void SetLookSensitivity(float sensitivity)
        {
            seatedLookSensitivity = Mathf.Clamp(sensitivity, 0.03f, 0.4f);
        }

    }
}