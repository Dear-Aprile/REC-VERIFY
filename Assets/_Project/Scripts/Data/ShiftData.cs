using System;
using System.Collections.Generic;
using UnityEngine;

namespace RecVerify.Data
{
    public enum SurveyQuestionType
    {
        Observation,      // 유형 A: 관측 검증 (YES/NO + 증거 사진 대조)
        PersonalChoice,   // 유형 B/C: 일상·개인·기억 콜백 다지선다 (최대 3지선다)
        LookBehindCheck   // 유형 B(행동): 실제 [3] 뒤돌아보기 수행 여부 감지
    }

    public enum BehindSoundCue
    {
        None,
        Knock,
        Footstep
    }

    [Serializable]
    public class SurveyFollowUp
    {
        [TextArea(1, 3)]
        [Tooltip("비어 있으면 꼬리질문 없이 다음 문항으로 이동 ({KEY} 콜백 치환 지원)")]
        public string promptText = "";

        [Header("꼬리질문 선택지 (비워둔 버튼은 자동 숨김)")]
        public string choiceA = "";
        public string choiceB = "";
        public string choiceC = "";

        [Header("선택 후 짧은 반응 문구")]
        public string reactionA = "";
        public string reactionB = "";
        public string reactionC = "";

        [Header("연출 & 기록")]
        public bool triggerUneasyGlitch = true;
        public BehindSoundCue behindSoundCue = BehindSoundCue.None;
        public bool scareOnPick = false;
        [Tooltip("꼬리질문 답변을 별도 키로 저장할 경우 입력")]
        public string followUpAnswerKey = "";

        public bool HasContent => !string.IsNullOrWhiteSpace(promptText);

        public string GetChoice(int index)
        {
            return index switch
            {
                0 => choiceA,
                1 => choiceB,
                2 => choiceC,
                _ => ""
            };
        }

        public string GetReaction(int index)
        {
            return index switch
            {
                0 => reactionA,
                1 => reactionB,
                2 => reactionC,
                _ => ""
            };
        }
    }

    [Serializable]
    public class SurveyQuestionData
    {
        [Header("질문 유형")]
        public SurveyQuestionType questionType = SurveyQuestionType.Observation;

        [TextArea(2, 4)]
        [Tooltip("기억 콜백 시 {DAY1_ALONE}, {DAY1_SLEEPY}처럼 중괄호 키를 넣으면 과거 답변으로 자동 치환")]
        public string questionText = "Q1. 구역 B 관측창 너머에서 이상 형체를 촬영했습니까?";

        [Header("유형 A: 관측 검증 설정")]
        public string targetAnomalyId = "ANM_ZONE_B";
        public bool anomalyExistsInShift = true;

        [Header("유형 B/C: 선택지 (비워둔 버튼은 자동 숨김)")]
        public string choiceA = "예";
        public string choiceB = "아니오";
        public string choiceC = "";
        public string answerKey = "";

        [Header("선택지별 꼬리질문 (비워두면 생략)")]
        public SurveyFollowUp followUpForA = new SurveyFollowUp();
        public SurveyFollowUp followUpForB = new SurveyFollowUp();
        public SurveyFollowUp followUpForC = new SurveyFollowUp();

        [Header("실시간 공포 연출 연동")]
        public BehindSoundCue behindSoundCue = BehindSoundCue.None;
        public bool showCorruptedPastPhoto = false;

        public SurveyFollowUp GetFollowUp(int choiceIndex)
        {
            SurveyFollowUp fu = choiceIndex switch
            {
                0 => followUpForA,
                1 => followUpForB,
                2 => followUpForC,
                _ => null
            };
            return (fu != null && fu.HasContent) ? fu : null;
        }
    }

    [CreateAssetMenu(fileName = "Shift_01", menuName = "REC Verify/Shift Data")]
    public class ShiftData : ScriptableObject
    {
        [Header("일차(Day) 기본 정보 & 암전 브리핑")]
        public int shiftNumber = 1;
        public string shiftTitle = "DAY 01";
        public string daySubtitle = "근무 개시";
        public string timeLabel = "02:00 AM";

        [TextArea(2, 3)]
        public string briefingText = "시설 야간 관측을 시작합니다. 이상 현상을 캠코더로 3초간 녹화한 뒤 단말기에 보고하십시오.";

        [Header("공간 개방 & 분위기 변화")]
        public List<string> lockedDoorNames = new List<string>();

        [Range(0.5f, 6f)]
        public float observationLightIntensity = 3.5f;

        [Header("이번 일차에 시설에 실제로 나타날 이상 현상 ID 목록")]
        public List<string> activeAnomalyIds = new List<string>();

        [Header("이번 일차의 설문 질문 목록 (순서대로 출제)")]
        public List<SurveyQuestionData> questions = new List<SurveyQuestionData>();
    }
}