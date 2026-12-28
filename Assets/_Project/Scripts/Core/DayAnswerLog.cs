using System.Collections.Generic;
using UnityEngine;

namespace RecVerify.Core
{
    public class DayAnswerLog : MonoBehaviour
    {
        public static DayAnswerLog Instance { get; private set; }

        private readonly Dictionary<string, string> _personalAnswers = new Dictionary<string, string>();

        public int TotalLookBehindCount { get; private set; }
        public bool LookedBehindForCurrentQuestion { get; private set; }
        public bool ObeyedLookBehindCheck { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void RecordPersonalAnswer(string key, string answerText)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            _personalAnswers[key.Trim()] = answerText;
        }

        public string GetPersonalAnswer(string key, string fallback = "기억나지 않음")
        {
            if (string.IsNullOrWhiteSpace(key)) return fallback;
            return _personalAnswers.TryGetValue(key.Trim(), out string val) ? val : fallback;
        }

        /// <summary>
        /// 질문 문구 안의 {DAY1_ALONE} 같은 태그를 과거 플레이어 답변으로 실시간 치환
        /// </summary>
        public string FormatQuestionText(string template)
        {
            if (string.IsNullOrEmpty(template)) return string.Empty;

            string result = template;
            foreach (var pair in _personalAnswers)
            {
                result = result.Replace("{" + pair.Key + "}", pair.Value);
            }
            return result;
        }

        public void NotifyLookedBehind()
        {
            TotalLookBehindCount++;
            LookedBehindForCurrentQuestion = true;
        }

        public void ResetQuestionLookBehindFlag()
        {
            LookedBehindForCurrentQuestion = false;
        }

        public void SetLookBehindCheckResult(bool obeyed)
        {
            ObeyedLookBehindCheck = obeyed;
        }

        public string BuildObserverSummary()
        {
            string alone = GetPersonalAnswer("DAY1_ALONE", "응답 없음");
            string sound = GetPersonalAnswer("DAY2_SOUND", "응답 없음");
            string behind = ObeyedLookBehindCheck ? "직접 뒤를 확인함" : "등 뒤를 외면함";
            return $"[심리 로그] 1일차 응답: \"{alone}\"  |  2일차 청취: \"{sound}\"  |  행동: {behind} (총 뒤돌아봄 {TotalLookBehindCount}회)";
        }
    }
}