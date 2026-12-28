using System;
using System.Collections.Generic;
using UnityEngine;

namespace RecVerify.Data
{
    [Serializable]
    public class SurveyQuestionData
    {
        [TextArea(2, 4)]
        public string questionText = "Q1. DID YOU RECORD AN ANOMALY IN THIS ZONE?";

        [Tooltip("이 질문과 연결된 이상 현상 ID (예: ANM_ZONE_B)")]
        public string targetAnomalyId = "ANM_ZONE_B";

        [Tooltip("체크(ON): 이번 교대에 실제로 존재하는 이상 현상 (사진+YES가 정답) / 해제(OFF): 정상 구역 함정 질문 (NO가 정답)")]
        public bool anomalyExistsInShift = true;
    }

    [CreateAssetMenu(fileName = "Shift_01", menuName = "REC Verify/Shift Data")]
    public class ShiftData : ScriptableObject
    {
        [Header("교대(Shift) 기본 정보")]
        public int shiftNumber = 1;
        public string shiftTitle = "SHIFT 01";

        [Header("이번 교대에 시설에 실제로 나타날 이상 현상 ID 목록")]
        public List<string> activeAnomalyIds = new List<string>();

        [Header("이번 교대의 설문 질문 목록 (순서대로 출제)")]
        public List<SurveyQuestionData> questions = new List<SurveyQuestionData>();
    }
}