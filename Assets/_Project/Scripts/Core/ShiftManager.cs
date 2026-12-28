using System.Collections.Generic;
using TMPro;
using UnityEngine;
using RecVerify.Anomaly;
using RecVerify.Data;
using RecVerify.Player;
using System;

namespace RecVerify.Core
{
    public class ShiftManager : MonoBehaviour
    {
        [Header("교대 데이터 순서 (Shift_01, Shift_02...)")]
        [SerializeField] private List<ShiftData> shifts = new List<ShiftData>();

        [Header("시설에 배치된 모든 이상 현상 오브젝트 등록")]
        [SerializeField] private List<AnomalyTarget> facilityAnomalies = new List<AnomalyTarget>();

        [Header("연동 컴포넌트")]
        [SerializeField] private CamcorderController camcorderController;
        [SerializeField] private TextMeshProUGUI hudRecText;

        private int _currentShiftIndex = 0;

        public ShiftData CurrentShift =>
            (_currentShiftIndex >= 0 && _currentShiftIndex < shifts.Count) ? shifts[_currentShiftIndex] : null;

        public bool IsAllShiftsCompleted => _currentShiftIndex >= shifts.Count;
        public int CurrentShiftIndex => _currentShiftIndex;
        public int TotalShifts => shifts.Count;

        public event Action OnAllShiftsCompleted;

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

        public void LoadShift(int index)
        {
            _currentShiftIndex = index;

            if (camcorderController != null)
            {
                camcorderController.ClearAllEvidences();
            }

            if (IsAllShiftsCompleted)
            {
                SetAllAnomaliesInactive();
                if (hudRecText != null) hudRecText.text = "REC  |  ALL SHIFTS DONE";
                Debug.Log("[ShiftManager] 모든 교대(Shift)를 완료했습니다!");
                OnAllShiftsCompleted?.Invoke();
                return;
            }

            ShiftData shift = CurrentShift;

            // 이번 Shift의 activeAnomalyIds에 포함된 이상 현상만 켜고, 나머지는 숨김
            for (int i = 0; i < facilityAnomalies.Count; i++)
            {
                AnomalyTarget anomaly = facilityAnomalies[i];
                if (anomaly == null) continue;

                anomaly.ResetRecordState();
                bool shouldBeActive = shift.activeAnomalyIds.Contains(anomaly.AnomalyId);
                anomaly.gameObject.SetActive(shouldBeActive);
            }

            if (hudRecText != null)
            {
                hudRecText.text = $"REC  |  {shift.shiftTitle}";
            }

            Debug.Log($"[ShiftManager] {shift.shiftTitle} 시작 — 활성 이상 현상 {shift.activeAnomalyIds.Count}개");
        }

        public void AdvanceToNextShift()
        {
            LoadShift(_currentShiftIndex + 1);
        }

        private void SetAllAnomaliesInactive()
        {
            for (int i = 0; i < facilityAnomalies.Count; i++)
            {
                if (facilityAnomalies[i] != null)
                {
                    facilityAnomalies[i].gameObject.SetActive(false);
                }
            }
        }
    }
}