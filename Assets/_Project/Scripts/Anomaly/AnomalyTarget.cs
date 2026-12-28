using System.Collections.Generic;
using UnityEngine;

namespace RecVerify.Anomaly
{
    public class AnomalyTarget : MonoBehaviour
    {
        // 씬에 활성화되어 있는 모든 이상 현상을 자동 등록 (매 프레임 FindObjects 호출 방지)
        public static readonly List<AnomalyTarget> ActiveAnomalies = new List<AnomalyTarget>();

        [Header("이상 현상 기본 정보 (추후 설문 단말기 연동)")]
        [SerializeField] private string anomalyId = "ANM_001";
        [SerializeField] private string displayName = "UNKNOWN FIGURE";

        [Header("촬영 및 감지 설정")]
        [Tooltip("비워두면 오브젝트 중심을 기준으로 판정합니다.")]
        [SerializeField] private Transform detectionPoint;
        [SerializeField] private float maxRecordDistance = 14f;
        [SerializeField] private float requiredRecordTime = 3.0f;
        [Range(0f, 1f)]
        [SerializeField] private float glitchProximityIntensity = 0.65f;

        [Header("촬영 완료 후 연출")]
        [Tooltip("체크(ON): 사진 캡처 완료 직후 현장에서 즉시 사라짐 (형체류 권장)")]
        [SerializeField] private bool disappearOnRecord = false;

        [Tooltip("물건 소실형 이상 현상 전용: 이 이상 현상이 켜질 때 대신 숨길 정상 오브젝트")]
        [SerializeField] private GameObject hideWhenActiveObject;

        public string AnomalyId => anomalyId;
        public string DisplayName => displayName;
        public Vector3 TargetPosition => detectionPoint != null ? detectionPoint.position : transform.position;
        public float MaxRecordDistance => maxRecordDistance;
        public float RequiredRecordTime => requiredRecordTime;
        public float GlitchProximityIntensity => glitchProximityIntensity;
        public bool IsRecorded { get; private set; }
        public GameObject LinkedNormalObject => hideWhenActiveObject;

        // 은신 이상 현상이 숨어 있는 동안 캠코더가 감지하지 못하게 막는 스위치
        public bool IsDetectable { get; set; } = true;

        private void OnEnable()
        {
            if (!ActiveAnomalies.Contains(this))
            {
                ActiveAnomalies.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveAnomalies.Remove(this);
        }

        public void MarkRecorded()
        {
            IsRecorded = true;
            Debug.Log($"[AnomalyTarget] 증거 촬영 완료: {anomalyId} ({displayName})");

            if (disappearOnRecord)
            {
                gameObject.SetActive(false);
            }
        }

        public void ResetRecordState()
        {
            IsRecorded = false;
        }
        public void SyncLinkedNormalObject(bool anomalyActive)
        {
            if (hideWhenActiveObject != null)
            {
                hideWhenActiveObject.SetActive(!anomalyActive);
            }
        }
    }
}