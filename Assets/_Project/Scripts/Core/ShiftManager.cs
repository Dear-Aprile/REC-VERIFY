using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using RecVerify.Anomaly;
using RecVerify.Audio;
using RecVerify.Data;
using RecVerify.Interaction;
using RecVerify.Player;
using UnityEngine.InputSystem;

namespace RecVerify.Core
{
    public class ShiftManager : MonoBehaviour
    {
        [Header("일차(Day) 데이터 순서 (Shift_01 ~ Shift_05)")]
        [SerializeField] private List<ShiftData> shifts = new List<ShiftData>();

        [Header("시설 이상 현상 · 문 · 조명 등록")]
        [SerializeField] private List<AnomalyTarget> facilityAnomalies = new List<AnomalyTarget>();
        [SerializeField] private List<FacilityDoor> facilityDoors = new List<FacilityDoor>();
        [SerializeField] private Light observationLight;

        [Header("연동 컴포넌트")]
        [SerializeField] private CamcorderController camcorderController;
        [SerializeField] private TextMeshProUGUI hudRecText;

        [Header("일차 전환 암전 브리핑 UI (DayTransition_Panel)")]
        [SerializeField] private GameObject transitionPanel;
        [SerializeField] private CanvasGroup transitionCanvasGroup;
        [SerializeField] private TextMeshProUGUI transitionDayText;
        [SerializeField] private TextMeshProUGUI transitionSubText;
        [SerializeField] private TextMeshProUGUI transitionBriefingText;
        [SerializeField] private float briefingHoldDuration = 2.6f;

        private int _currentShiftIndex = 0;
        private Texture2D _archivedPastPhoto;
        private Coroutine _transitionCoroutine;

        public ShiftData CurrentShift =>
            (_currentShiftIndex >= 0 && _currentShiftIndex < shifts.Count) ? shifts[_currentShiftIndex] : null;

        public bool IsAllShiftsCompleted => _currentShiftIndex >= shifts.Count;
        public int CurrentShiftIndex => _currentShiftIndex;
        public int TotalShifts => shifts.Count;
        public Texture2D ArchivedPastPhoto => _archivedPastPhoto;

        public event Action OnAllShiftsCompleted;

        private void Awake()
        {
            if (transitionPanel != null) transitionPanel.SetActive(false);

            // 씬의 문을 수동 등록하지 않았더라도 자동 수집
            if (facilityDoors.Count == 0)
            {
                facilityDoors.AddRange(FindObjectsByType<FacilityDoor>(FindObjectsSortMode.None));
            }
        }

        private void Start()
        {
            if (shifts.Count > 0)
            {
                LoadShift(0);
            }
            else
            {
                Debug.LogWarning("[ShiftManager] 등록된 ShiftData가 없습니다!");
            }
        }

        private void OnDestroy()
        {
            if (_archivedPastPhoto != null)
            {
                Destroy(_archivedPastPhoto);
                _archivedPastPhoto = null;
            }
        }

        public void LoadShift(int index)
        {
            // 과거 사진 변조 연출용: 1~2일차 스냅샷이 있고 아직 보관본이 없으면 1장 복사 보관
            TryArchiveFirstSnapshot();

            _currentShiftIndex = index;

            if (camcorderController != null)
            {
                camcorderController.ClearAllEvidences();
            }

            if (IsAllShiftsCompleted)
            {
                SetAllAnomaliesInactive();
                if (hudRecText != null) hudRecText.text = "REC  |  근무 종료";
                OnAllShiftsCompleted?.Invoke();
                return;
            }

            ShiftData shift = CurrentShift;

            // 1. 이번 일차 이상현상 활성/비활성 결정 (공유 정상 소품은 하나라도 숨김 요청이 있으면 숨김 유지)
            HashSet<GameObject> normalObjectsToHide = new HashSet<GameObject>();
            for (int i = 0; i < facilityAnomalies.Count; i++)
            {
                AnomalyTarget anomaly = facilityAnomalies[i];
                if (anomaly == null) continue;

                anomaly.ResetRecordState();
                bool shouldBeActive = shift.activeAnomalyIds.Contains(anomaly.AnomalyId);
                anomaly.gameObject.SetActive(shouldBeActive);

                if (shouldBeActive && anomaly.LinkedNormalObject != null)
                {
                    normalObjectsToHide.Add(anomaly.LinkedNormalObject);
                }
            }

            for (int i = 0; i < facilityAnomalies.Count; i++)
            {
                AnomalyTarget anomaly = facilityAnomalies[i];
                if (anomaly == null || anomaly.LinkedNormalObject == null) continue;

                bool shouldHide = normalObjectsToHide.Contains(anomaly.LinkedNormalObject);
                anomaly.LinkedNormalObject.SetActive(!shouldHide);
            }

            // 2. 일차별 공간 개방/잠금 적용
            for (int i = 0; i < facilityDoors.Count; i++)
            {
                FacilityDoor door = facilityDoors[i];
                if (door == null) continue;

                door.CloseDoor();
                bool shouldLock = shift.lockedDoorNames != null && shift.lockedDoorNames.Contains(door.DoorName);
                door.SetLocked(shouldLock);
            }

            // 3. 날이 갈수록 관측실 조명 광량 점진 저하
            if (observationLight != null)
            {
                observationLight.intensity = shift.observationLightIntensity;
            }

            if (hudRecText != null)
            {
                hudRecText.text = $"REC  |  {shift.shiftTitle}";
            }

            Debug.Log($"[ShiftManager] {shift.shiftTitle} ({shift.daySubtitle}) 시작");
        }

        public void AdvanceToNextShift()
        {
            LoadShift(_currentShiftIndex + 1);
            if (!IsAllShiftsCompleted)
            {
                PlayCurrentDayBriefingCard();
            }
        }

        public void PlayCurrentDayBriefingCard()
        {
            if (transitionPanel == null || CurrentShift == null) return;

            if (_transitionCoroutine != null) StopCoroutine(_transitionCoroutine);
            _transitionCoroutine = StartCoroutine(BriefingCardRoutine(CurrentShift));
        }

        private IEnumerator BriefingCardRoutine(ShiftData shift)
        {
            if (transitionDayText != null)
                transitionDayText.text = $"{shift.shiftTitle}  —  {shift.daySubtitle}";
            if (transitionSubText != null)
                transitionSubText.text = $"시각 {shift.timeLabel}   |   출현 보고 대상 {shift.questions.Count}문항";
            if (transitionBriefingText != null)
                transitionBriefingText.text = shift.briefingText;

            transitionPanel.SetActive(true);
            HorrorAudioManager.Instance?.PlayTerminalBeep(0.75f);

            // 암전 페이드 인
            if (transitionCanvasGroup != null)
            {
                transitionCanvasGroup.alpha = 0f;
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime * 3.5f;
                    transitionCanvasGroup.alpha = Mathf.Clamp01(t);
                    yield return null;
                }
            }

            float holdTimer = 0f;
            while (holdTimer < briefingHoldDuration)
            {
                bool wantsSkip = holdTimer > 0.25f
                    && ((Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
                        || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame));
                if (wantsSkip) break;

                holdTimer += Time.deltaTime;
                yield return null;
            }   

            // 암전 페이드 아웃
            if (transitionCanvasGroup != null)
            {
                float t = 1f;
                while (t > 0f)
                {
                    t -= Time.deltaTime * 2.2f;
                    transitionCanvasGroup.alpha = Mathf.Clamp01(t);
                    yield return null;
                }
            }

            transitionPanel.SetActive(false);
            _transitionCoroutine = null;
        }

        private void TryArchiveFirstSnapshot()
        {
            if (_archivedPastPhoto != null || camcorderController == null) return;
            if (camcorderController.CapturedEvidences.Count == 0) return;

            Texture2D src = camcorderController.CapturedEvidences[0].Snapshot;
            if (src == null) return;

            _archivedPastPhoto = new Texture2D(src.width, src.height, src.format, false);
            _archivedPastPhoto.SetPixels(src.GetPixels());
            _archivedPastPhoto.Apply();
        }

        private void SetAllAnomaliesInactive()
        {
            for (int i = 0; i < facilityAnomalies.Count; i++)
            {
                if (facilityAnomalies[i] != null)
                    facilityAnomalies[i].gameObject.SetActive(false);
                facilityAnomalies[i].SyncLinkedNormalObject(false);
            }
        }
    }
}