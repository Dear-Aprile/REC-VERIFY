using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RecVerify.Anomaly;
using RecVerify.VFX;
using RecVerify.Audio;

namespace RecVerify.Player
{
    public class CapturedEvidence
    {
        public string AnomalyId;
        public string DisplayName;
        public Texture2D Snapshot;
    }

    public class CamcorderController : MonoBehaviour
    {
        [Header("필수 컴포넌트 연결")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private BodycamGlitchController glitchController;

        [Header("줌 & 시야각(FOV) 설정")]
        [SerializeField] private float normalFov = 70f;
        [SerializeField] private float minAimFov = 22f;
        [SerializeField] private float maxAimFov = 60f;
        [SerializeField] private float zoomStep = 6f;
        [SerializeField] private float fovSmoothSpeed = 12f;

        [Header("피사체 프레임 판정 범위 (화면 중앙 0.5 기준)")]
        [SerializeField] private float frameHalfMargin = 0.22f;
        [SerializeField] private float closeRangeDistance = 3.0f;
        [SerializeField] private float closeFrameHalfMargin = 0.42f;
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

        // 이번 교대(Shift)에서 촬영한 모든 증거 사진 목록
        private readonly List<CapturedEvidence> _capturedEvidences = new List<CapturedEvidence>();
        private Coroutine _previewCoroutine;

        public IReadOnlyList<CapturedEvidence> CapturedEvidences => _capturedEvidences;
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
            ClearAllEvidences();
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

        public bool HasRecordedAnomaly(string anomalyId)
        {
            if (string.IsNullOrEmpty(anomalyId)) return false;

            for (int i = 0; i < _capturedEvidences.Count; i++)
            {
                if (_capturedEvidences[i].AnomalyId == anomalyId) return true;
            }
            return false;
        }

        public int FindEvidenceIndex(string anomalyId)
        {
            if (string.IsNullOrEmpty(anomalyId)) return -1;

            for (int i = 0; i < _capturedEvidences.Count; i++)
            {
                if (_capturedEvidences[i].AnomalyId == anomalyId) return i;
            }
            return -1;
        }

        /// <summary>
        /// 다음 교대(Shift)로 넘어갈 때 이전 교대 스냅샷 메모리를 전부 해제하고 비움
        /// </summary>
        public void ClearAllEvidences()
        {
            for (int i = 0; i < _capturedEvidences.Count; i++)
            {
                if (_capturedEvidences[i].Snapshot != null)
                {
                    Destroy(_capturedEvidences[i].Snapshot);
                }
            }
            _capturedEvidences.Clear();

            if (snapshotPreviewUI != null)
            {
                snapshotPreviewUI.texture = null;
                snapshotPreviewUI.gameObject.SetActive(false);
            }
        }

        private void HandleAimAndZoom()
        {
            bool wantsAim = _input.Player.AimCamcorder.IsPressed();

            if (wantsAim != _isAiming)
            {
                _isAiming = wantsAim;
                if (viewfinderRoot != null) viewfinderRoot.SetActive(_isAiming);
                if (!_isAiming) _targetAimFov = maxAimFov;

                HorrorAudioManager.Instance?.PlayCamcorderAim(_isAiming);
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

            Vector3 camPos = playerCamera.transform.position;

            // 1순위: 화면 정중앙 레이캐스트 (큰 오브젝트·인영에 바짝 붙어도 콜라이더만 조준하면 즉시 인식)
            AnomalyTarget bestTarget = DetectByCenterRay(camPos);

            // 2순위: 뷰파인더 프레임 검사 (콜라이더가 없는 스크래치·낙서·소실 자국 포함)
            if (bestTarget == null)
            {
                float closestCenterDist = float.MaxValue;

                foreach (AnomalyTarget anomaly in AnomalyTarget.ActiveAnomalies)
                {
                    if (anomaly == null || !anomaly.IsDetectable) continue;

                    Vector3 targetPos = anomaly.TargetPosition;
                    float distance = Vector3.Distance(camPos, targetPos);
                    if (distance > anomaly.MaxRecordDistance) continue;

                    Vector3 vp = playerCamera.WorldToViewportPoint(targetPos);
                    if (vp.z <= 0.01f) continue;

                    // 가까이 접근할수록 프레임 허용 범위를 부드럽게 확장 (0.22 -> 0.42)
                    float closeT = Mathf.InverseLerp(closeRangeDistance, 0.5f, distance);
                    float effectiveMargin = Mathf.Lerp(frameHalfMargin, closeFrameHalfMargin, closeT);
                    if (Mathf.Abs(vp.x - 0.5f) > effectiveMargin || Mathf.Abs(vp.y - 0.5f) > effectiveMargin)
                        continue;

                    if (!IsLineOfSightClear(camPos, targetPos, distance, anomaly))
                        continue;

                    float centerDist = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f));
                    if (centerDist < closestCenterDist)
                    {
                        closestCenterDist = centerDist;
                        bestTarget = anomaly;
                    }
                }
            }

            if (bestTarget != _detectedTarget)
            {
                _recordProgress = 0f;
                _detectedTarget = bestTarget;
            }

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

        private AnomalyTarget DetectByCenterRay(Vector3 camPos)
        {
            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit[] hits = Physics.RaycastAll(ray, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearestDist = float.MaxValue;
            RaycastHit nearestHit = default;
            bool foundHit = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTr = hits[i].transform;
                if (hitTr == transform || hitTr.IsChildOf(transform)) continue;

                if (hits[i].distance < nearestDist)
                {
                    nearestDist = hits[i].distance;
                    nearestHit = hits[i];
                    foundHit = true;
                }
            }

            if (!foundHit) return null;

            AnomalyTarget hitAnomaly = nearestHit.transform.GetComponentInParent<AnomalyTarget>();
            if (hitAnomaly != null && hitAnomaly.IsDetectable && nearestDist <= hitAnomaly.MaxRecordDistance)
            {
                return hitAnomaly;
            }

            return null;
        }

        private bool IsLineOfSightClear(Vector3 camPos, Vector3 targetPos, float distance, AnomalyTarget anomaly)
        {
            // 대상 점 직전(distance - 0.05f)까지만 검사해 뒤쪽 벽·바닥·책상 오판을 방지
            float checkDistance = distance - 0.05f;
            if (checkDistance <= 0.05f) return true;

            Vector3 dir = (targetPos - camPos) / distance;
            RaycastHit[] hits = Physics.RaycastAll(camPos, dir, checkDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTr = hits[i].transform;
                if (hitTr == transform || hitTr.IsChildOf(transform)) continue;
                if (hitTr == anomaly.transform || hitTr.IsChildOf(anomaly.transform)) continue;
                return false;
            }

            return true;
        }

        private void HandleRecording()
        {
            if (_detectedTarget == null || _detectedTarget.IsRecorded || _isCapturing)
            {
                _recordProgress = 0f;
                return;
            }

            if (_input.Player.Record.IsPressed())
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
            yield return new WaitForEndOfFrame();

            RenderTexture rt = RenderTexture.GetTemporary(snapshotWidth, snapshotHeight, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = playerCamera.targetTexture;

            playerCamera.targetTexture = rt;
            playerCamera.Render();

            RenderTexture.active = rt;
            Texture2D snapshot = new Texture2D(snapshotWidth, snapshotHeight, TextureFormat.RGB24, false);
            snapshot.ReadPixels(new Rect(0, 0, snapshotWidth, snapshotHeight), 0, 0);
            snapshot.Apply();

            playerCamera.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);

            // 이미 같은 ID의 사진이 있으면 교체, 없으면 앨범에 추가
            int existingIdx = FindEvidenceIndex(target.AnomalyId);
            if (existingIdx >= 0)
            {
                if (_capturedEvidences[existingIdx].Snapshot != null)
                {
                    Destroy(_capturedEvidences[existingIdx].Snapshot);
                }
                _capturedEvidences[existingIdx].Snapshot = snapshot;
            }
            else
            {
                _capturedEvidences.Add(new CapturedEvidence
                {
                    AnomalyId = target.AnomalyId,
                    DisplayName = target.DisplayName,
                    Snapshot = snapshot
                });
            }

            target.MarkRecorded();

            HorrorAudioManager.Instance?.PlayShutterCapture();

            if (glitchController != null)
            {
                glitchController.TriggerGlitchBurst(duration: 0.45f, glitchPeak: 0.85f, noisePeak: 0.5f);
            }

            ShowSnapshotPreview(snapshot);

            _recordProgress = 0f;
            _isCapturing = false;
        }

        private void ShowSnapshotPreview(Texture2D texture)
        {
            if (snapshotPreviewUI == null) return;

            snapshotPreviewUI.texture = texture;
            snapshotPreviewUI.gameObject.SetActive(true);

            if (_previewCoroutine != null) StopCoroutine(_previewCoroutine);
            _previewCoroutine = StartCoroutine(HidePreviewAfterDelay());
        }

        private IEnumerator HidePreviewAfterDelay()
        {
            yield return new WaitForSeconds(previewShowDuration);
            if (snapshotPreviewUI != null) snapshotPreviewUI.gameObject.SetActive(false);
            _previewCoroutine = null;
        }

        private void UpdateViewfinderUI()
        {
            if (zoomText != null && playerCamera != null)
            {
                float zoomFactor = maxAimFov / Mathf.Max(1f, playerCamera.fieldOfView);
                zoomText.text = $"배율 {zoomFactor:F1}x  |  보관 {_capturedEvidences.Count}장";
            }

            if (_detectedTarget == null)
            {
                SetReticleVisual(new Color(1f, 1f, 1f, 0.55f), "탐색 중...", false);
            }
            else if (_detectedTarget.IsRecorded)
            {
                SetReticleVisual(new Color(0.35f, 1f, 0.55f, 0.9f), $"촬영 완료: {_detectedTarget.DisplayName}", false);
            }
            else if (_input.Player.Record.IsPressed())
            {
                int percent = Mathf.RoundToInt(_recordProgress * 100f);
                SetReticleVisual(new Color(1f, 0.25f, 0.25f, 1f), $"녹화 중... {percent}%", true);
            }
            else
            {
                SetReticleVisual(new Color(1f, 0.8f, 0.25f, 0.95f), "이상 신호 감지 — [R] 길게 눌러 녹화", false);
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
        public void SetNormalFov(float fov)
        {
            normalFov = Mathf.Clamp(fov, 60f, 95f);
            if (!_isAiming && playerCamera != null)
            {
                playerCamera.fieldOfView = normalFov;
            }
        }
    }
}