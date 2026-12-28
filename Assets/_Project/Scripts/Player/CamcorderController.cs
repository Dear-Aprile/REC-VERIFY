using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RecVerify.Anomaly;
using RecVerify.VFX;

namespace RecVerify.Player
{
    public class CamcorderController : MonoBehaviour
    {
        [Header("필수 컴포넌트 연결")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private BodycamGlitchController glitchController;

        [Header("줌 & 시야각(FOV) 설정")]
        [SerializeField] private float normalFov = 70f;
        [SerializeField] private float minAimFov = 22f; // 최대 줌인 (약 3.0x)
        [SerializeField] private float maxAimFov = 60f; // 기본 뷰파인더 (1.0x)
        [SerializeField] private float zoomStep = 6f;
        [SerializeField] private float fovSmoothSpeed = 12f;

        [Header("피사체 프레임 판정 범위 (화면 중앙 0.5 기준)")]
        [Tooltip("0.22이면 화면 중앙 가로/세로 0.28 ~ 0.72 안에 들어왔을 때 감지")]
        [SerializeField] private float frameHalfMargin = 0.22f;
        [SerializeField] private float progressDecaySpeed = 0.7f;

        [Header("스냅샷 캡처 설정 (16:9 저해상도 바디캠 증거 사진)")]
        [SerializeField] private int snapshotWidth = 512;
        [SerializeField] private int snapshotHeight = 288;
        [SerializeField] private float previewShowDuration = 4.5f;

        [Header("뷰파인더 UI 연결")]
        [SerializeField] private GameObject viewfinderRoot;
        [SerializeField] private TextMeshProUGUI reticleText;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI zoomText;
        [SerializeField] private GameObject recordBarBg;
        [SerializeField] private RectTransform recordBarFill;
        [SerializeField] private RawImage snapshotPreviewUI;

        private GameInputActions _input;
        private bool _isAiming;
        private float _targetAimFov;

        private AnomalyTarget _detectedTarget;
        private float _recordProgress;
        private bool _wasGlitchDriven;
        private bool _isCapturing;

        private Texture2D _lastCapturedSnapshot;
        private AnomalyTarget _lastRecordedAnomaly;
        private Coroutine _previewCoroutine;

        // 추후 Phase 4 설문 단말기에서 방금 찍은 사진과 대상을 꺼내 쓰는 프로퍼티
        public Texture2D LastCapturedSnapshot => _lastCapturedSnapshot;
        public AnomalyTarget LastRecordedAnomaly => _lastRecordedAnomaly;
        public bool IsAiming => _isAiming;

        private void Awake()
        {
            _input = new GameInputActions();
            _targetAimFov = maxAimFov;

            if (viewfinderRoot != null) viewfinderRoot.SetActive(false);
            if (recordBarBg != null) recordBarBg.SetActive(false);
            if (snapshotPreviewUI != null) snapshotPreviewUI.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _input.Player.Enable();
        }

        private void OnDisable()
        {
            _input.Player.Disable();
            ClearGlitchIfDriven();
        }

        private void OnDestroy()
        {
            _input.Dispose();

            // 런타임에 동적 생성한 Texture2D 메모리 해제
            if (_lastCapturedSnapshot != null)
            {
                Destroy(_lastCapturedSnapshot);
            }
        }

        private void Update()
        {
            HandleAimAndZoom();

            if (_isAiming)
            {
                DetectAnomalyInFrame();
                HandleRecording();
                UpdateViewfinderUI();
            }
            else
            {
                _detectedTarget = null;
                _recordProgress = 0f;
                ClearGlitchIfDriven();
            }
        }

        private void HandleAimAndZoom()
        {
            bool wantsAim = _input.Player.AimCamcorder.IsPressed();

            if (wantsAim != _isAiming)
            {
                _isAiming = wantsAim;
                if (viewfinderRoot != null)
                {
                    viewfinderRoot.SetActive(_isAiming);
                }

                if (!_isAiming)
                {
                    _targetAimFov = maxAimFov; // 캠코더 내리면 줌 초기화
                }
            }

            if (_isAiming)
            {
                float scrollY = _input.Player.Zoom.ReadValue<Vector2>().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _targetAimFov -= Mathf.Sign(scrollY) * zoomStep;
                    _targetAimFov = Mathf.Clamp(_targetAimFov, minAimFov, maxAimFov);
                }
            }

            if (playerCamera != null)
            {
                float targetFov = _isAiming ? _targetAimFov : normalFov;
                float t = 1f - Mathf.Exp(-fovSmoothSpeed * Time.deltaTime);
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, t);
            }
        }

        private void DetectAnomalyInFrame()
        {
            if (playerCamera == null) return;

            AnomalyTarget bestTarget = null;
            float closestCenterDist = float.MaxValue;

            Vector3 camPos = playerCamera.transform.position;

            foreach (AnomalyTarget anomaly in AnomalyTarget.ActiveAnomalies)
            {
                if (anomaly == null) continue;

                Vector3 targetPos = anomaly.TargetPosition;
                float distance = Vector3.Distance(camPos, targetPos);
                if (distance > anomaly.MaxRecordDistance) continue;

                // 1단계: 월드 좌표 -> 카메라 화면 비율(Viewport: 0~1) 변환
                Vector3 vp = playerCamera.WorldToViewportPoint(targetPos);

                // 카메라 뒤쪽(z <= 0)이거나 중앙 조준 프레임 밖이면 제외
                if (vp.z <= 0f) continue;
                if (Mathf.Abs(vp.x - 0.5f) > frameHalfMargin || Mathf.Abs(vp.y - 0.5f) > frameHalfMargin)
                    continue;

                // 2단계: 벽에 가려져 있지 않은지 Raycast 시선(Line of Sight) 검증
                Vector3 dir = (targetPos - camPos).normalized;
                if (Physics.Raycast(camPos, dir, out RaycastHit hit, distance + 0.2f))
                {
                    bool hitTarget = hit.transform == anomaly.transform || hit.transform.IsChildOf(anomaly.transform);
                    if (!hitTarget) continue; // 벽이나 문에 가로막힘
                }

                float centerDist = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f));
                if (centerDist < closestCenterDist)
                {
                    closestCenterDist = centerDist;
                    bestTarget = anomaly;
                }
            }

            // 다른 대상으로 바뀌면 녹화 진행도 초기화
            if (bestTarget != _detectedTarget)
            {
                _recordProgress = 0f;
                _detectedTarget = bestTarget;
            }

            // 이상 현상을 조준 중이면 글리치/파형을 실시간으로 반응시킴
            if (_detectedTarget != null && !_detectedTarget.IsRecorded)
            {
                if (glitchController != null)
                {
                    float recordBonus = _recordProgress * 0.35f;
                    glitchController.SetProximityLevel(_detectedTarget.GlitchProximityIntensity + recordBonus);
                    _wasGlitchDriven = true;
                }
            }
            else
            {
                ClearGlitchIfDriven();
            }
        }

        private void HandleRecording()
        {
            if (_detectedTarget == null || _detectedTarget.IsRecorded || _isCapturing)
            {
                _recordProgress = 0f;
                return;
            }

            bool isHoldingRecord = _input.Player.Record.IsPressed();

            if (isHoldingRecord)
            {
                _recordProgress += Time.deltaTime / _detectedTarget.RequiredRecordTime;

                if (_recordProgress >= 1f)
                {
                    _recordProgress = 1f;
                    StartCoroutine(CaptureSnapshotRoutine(_detectedTarget));
                }
            }
            else if (_recordProgress > 0f)
            {
                _recordProgress = Mathf.Max(0f, _recordProgress - Time.deltaTime * progressDecaySpeed);
            }
        }

        private IEnumerator CaptureSnapshotRoutine(AnomalyTarget target)
        {
            _isCapturing = true;

            // 메인 프레임 렌더링이 완전히 끝난 안전한 타이밍까지 대기
            yield return new WaitForEndOfFrame();

            // 임시 RenderTexture로 현재 카메라 시점(HUD 제외 순수 3D+VFX 화면)을 찰칵 캡처
            RenderTexture rt = RenderTexture.GetTemporary(snapshotWidth, snapshotHeight, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = playerCamera.targetTexture;

            playerCamera.targetTexture = rt;
            playerCamera.Render();

            RenderTexture.active = rt;
            Texture2D snapshot = new Texture2D(snapshotWidth, snapshotHeight, TextureFormat.RGB24, false);
            snapshot.ReadPixels(new Rect(0, 0, snapshotWidth, snapshotHeight), 0, 0);
            snapshot.Apply();

            // 카메라 및 RenderTexture 상태 반드시 원복
            playerCamera.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);

            // 기존 스냅샷 메모리 정리 후 새 증거 사진 보관
            if (_lastCapturedSnapshot != null)
            {
                Destroy(_lastCapturedSnapshot);
            }
            _lastCapturedSnapshot = snapshot;
            _lastRecordedAnomaly = target;

            target.MarkRecorded();

            // 촬영 성공 피드백: 강한 글리치 폭발 + 좌측 하단 스냅샷 미리보기 표시
            if (glitchController != null)
            {
                glitchController.TriggerGlitchBurst(duration: 0.45f, glitchPeak: 0.85f, noisePeak: 0.5f);
            }

            ShowSnapshotPreview(_lastCapturedSnapshot);

            _recordProgress = 0f;
            _isCapturing = false;
        }

        private void ShowSnapshotPreview(Texture2D texture)
        {
            if (snapshotPreviewUI == null) return;

            snapshotPreviewUI.texture = texture;
            snapshotPreviewUI.gameObject.SetActive(true);

            if (_previewCoroutine != null)
            {
                StopCoroutine(_previewCoroutine);
            }
            _previewCoroutine = StartCoroutine(HidePreviewAfterDelay());
        }

        private IEnumerator HidePreviewAfterDelay()
        {
            yield return new WaitForSeconds(previewShowDuration);
            if (snapshotPreviewUI != null)
            {
                snapshotPreviewUI.gameObject.SetActive(false);
            }
            _previewCoroutine = null;
        }

        private void UpdateViewfinderUI()
        {
            if (zoomText != null && playerCamera != null)
            {
                float zoomFactor = maxAimFov / Mathf.Max(1f, playerCamera.fieldOfView);
                zoomText.text = $"ZOOM {zoomFactor:F1}x";
            }

            if (_detectedTarget == null)
            {
                SetReticleVisual(new Color(1f, 1f, 1f, 0.55f), "SCANNING...", false);
            }
            else if (_detectedTarget.IsRecorded)
            {
                SetReticleVisual(new Color(0.35f, 1f, 0.55f, 0.9f), $"CAPTURED: {_detectedTarget.DisplayName}", false);
            }
            else if (_input.Player.Record.IsPressed())
            {
                int percent = Mathf.RoundToInt(_recordProgress * 100f);
                SetReticleVisual(new Color(1f, 0.25f, 0.25f, 1f), $"RECORDING... {percent}%", true);
            }
            else
            {
                SetReticleVisual(new Color(1f, 0.8f, 0.25f, 0.95f), "ANOMALY DETECTED — HOLD [R] TO RECORD", false);
            }

            if (recordBarFill != null)
            {
                recordBarFill.localScale = new Vector3(_recordProgress, 1f, 1f);
            }
        }

        private void SetReticleVisual(Color color, string message, bool showBar)
        {
            if (reticleText != null) reticleText.color = color;
            if (statusText != null)
            {
                statusText.text = message;
                statusText.color = color;
            }
            if (recordBarBg != null) recordBarBg.SetActive(showBar);
        }

        private void ClearGlitchIfDriven()
        {
            if (_wasGlitchDriven && glitchController != null)
            {
                glitchController.SetProximityLevel(0f);
                _wasGlitchDriven = false;
            }
        }
    }
}