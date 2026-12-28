using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using RecVerify.Audio;
using RecVerify.Player;
using RecVerify.VFX;

namespace RecVerify.Core
{
    [Serializable]
    public class CCTVChannel
    {
        [Tooltip("모니터 좌측 코드 (예: CAM-01)")]
        public string channelCode = "CAM-01";

        [Tooltip("현장 구역 명칭 (예: 중앙 복도)")]
        public string locationName = "중앙 복도";

        public Camera camera;

        [Tooltip("체크 해제 시 기존 카메라에 붙은 FPS 제한 스크립트를 그대로 사용 (CAM-01 전용)")]
        public bool manageFps = true;
    }

    public class CCTVChannelSwitcher : MonoBehaviour
    {
        [Header("연동 컴포넌트")]
        [SerializeField] private OfficeViewController officeViewController;
        [SerializeField] private BodycamGlitchController glitchController;
        [SerializeField] private RenderTexture sharedRenderTexture;

        [Header("채널 목록 (CAM-01 ~ CAM-07)")]
        [SerializeField] private List<CCTVChannel> channels = new List<CCTVChannel>();

        [Header("CCTV 프레임 & 전환 연출 (직접 튜닝 영역)")]
        [SerializeField] private float targetFps = 12f;
        [SerializeField] private float scrollCooldown = 0.14f;
        [SerializeField] private float switchGlitchDuration = 0.18f;
        [Range(0f, 1f)][SerializeField] private float switchGlitchPeak = 0.55f;
        [Range(0f, 1f)][SerializeField] private float switchNoisePeak = 0.35f;

        [Header("CCTV 시점 전용 오버레이 UI")]
        [SerializeField] private GameObject overlayPanel;
        [SerializeField] private TextMeshProUGUI channelText;

        private int _currentIndex = 0;
        private float _renderTimer;
        private float _scrollLockTimer;

        public int CurrentChannelIndex => _currentIndex;

        private void Awake()
        {
            if (overlayPanel != null) overlayPanel.SetActive(false);

            if (sharedRenderTexture == null)
            {
                for (int i = 0; i < channels.Count; i++)
                {
                    if (channels[i].camera != null && channels[i].camera.targetTexture != null)
                    {
                        sharedRenderTexture = channels[i].camera.targetTexture;
                        break;
                    }
                }
            }

            for (int i = 0; i < channels.Count; i++)
            {
                Camera cam = channels[i].camera;
                if (cam == null) continue;

                if (sharedRenderTexture != null)
                {
                    cam.targetTexture = sharedRenderTexture;
                }

                if (channels[i].manageFps)
                {
                    cam.enabled = false;
                }
            }
        }

        private void Start()
        {
            if (channels.Count > 0)
            {
                ApplyChannel(0, playEffects: false);
            }
        }

        private void Update()
        {
            bool isPaused = Time.timeScale <= 0f;
            bool isCctvMode = officeViewController != null
                && officeViewController.CurrentMode == OfficeViewMode.CCTVMonitor
                && !isPaused;

            if (overlayPanel != null && overlayPanel.activeSelf != isCctvMode)
            {
                overlayPanel.SetActive(isCctvMode);
            }

            if (isCctvMode)
            {
                HandleChannelInput();
            }

            if (!isPaused)
            {
                TickActiveCameraRender();
            }
        }

        public void SwitchChannel(int delta)
        {
            if (channels.Count <= 1) return;

            int nextIndex = (_currentIndex + delta + channels.Count) % channels.Count;
            ApplyChannel(nextIndex, playEffects: true);
        }

        private void HandleChannelInput()
        {
            if (_scrollLockTimer > 0f)
            {
                _scrollLockTimer -= Time.unscaledDeltaTime;
            }

            if (Mouse.current != null && _scrollLockTimer <= 0f)
            {
                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    // 휠 위로: 이전 채널 / 휠 아래로: 다음 채널
                    SwitchChannel(scrollY > 0f ? -1 : 1);
                    _scrollLockTimer = scrollCooldown;
                    return;
                }
            }

            if (Keyboard.current == null) return;

            if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
            {
                SwitchChannel(-1);
            }
            else if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
            {
                SwitchChannel(1);
            }
        }

        private void ApplyChannel(int index, bool playEffects)
        {
            _currentIndex = Mathf.Clamp(index, 0, channels.Count - 1);
            _renderTimer = 0f;

            for (int i = 0; i < channels.Count; i++)
            {
                Camera cam = channels[i].camera;
                if (cam == null) continue;

                bool isSelected = (i == _currentIndex);
                cam.gameObject.SetActive(isSelected);

                if (isSelected && channels[i].manageFps)
                {
                    cam.enabled = false;
                    cam.Render();
                }
            }

            UpdateOverlayText();

            if (playEffects)
            {
                HorrorAudioManager.Instance?.PlayTerminalBeep(1.08f);
                glitchController?.TriggerGlitchBurst(switchGlitchDuration, switchGlitchPeak, switchNoisePeak);
            }
        }

        private void TickActiveCameraRender()
        {
            if (channels.Count == 0 || _currentIndex < 0 || _currentIndex >= channels.Count) return;

            CCTVChannel active = channels[_currentIndex];
            if (!active.manageFps || active.camera == null || !active.camera.gameObject.activeInHierarchy) return;

            float interval = 1f / Mathf.Max(1f, targetFps);
            _renderTimer += Time.deltaTime;
            if (_renderTimer >= interval)
            {
                _renderTimer -= interval;
                active.camera.Render();
            }
        }

        private void UpdateOverlayText()
        {
            if (channelText == null || channels.Count == 0) return;

            CCTVChannel active = channels[_currentIndex];
            channelText.text = $"{active.channelCode}  |  {active.locationName}   <color=#7C9BBF>[{_currentIndex + 1} / {channels.Count}]</color>";
        }
    }
}