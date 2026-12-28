using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RecVerify.Interaction;
using RecVerify.Player;
using RecVerify.VFX;

namespace RecVerify.Survey
{
    public class SurveyTerminal : MonoBehaviour, IInteractable
    {
        [Header("플레이어 & VFX 연결 (Player 오브젝트 등)")]
        [SerializeField] private FirstPersonBodycamController bodycamController;
        [SerializeField] private CamcorderController camcorderController;
        [SerializeField] private BodycamFlashController flashController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private BodycamGlitchController glitchController;
        [SerializeField] private LightStrobeController observationLightStrobe;

        [Header("설문 UI 연결 (Survey_Panel 하위)")]
        [SerializeField] private GameObject surveyPanel;
        [SerializeField] private RawImage snapshotImage;
        [SerializeField] private TextMeshProUGUI evidenceInfoText;
        [SerializeField] private TextMeshProUGUI questionText;
        [SerializeField] private TextMeshProUGUI resultText;
        [SerializeField] private Button yesButton;
        [SerializeField] private Button noButton;
        [SerializeField] private Button closeButton;

        [Header("현재 테스트 설문 설정 (Phase 4-2에서 ScriptableObject로 확장)")]
        [SerializeField] private string targetAnomalyId = "ANM_001";
        [SerializeField] private string currentQuestion = "Q1. DID YOU OBSERVE AND RECORD AN ANOMALY BEHIND THE ZONE B WINDOW?";

        private bool _isTerminalOpen;
        private bool _isVerifying;

        // 추후 저장/엔딩 시스템에 넘길 카운트
        public int TruthCount { get; private set; }
        public int LieCount { get; private set; }

        public string PromptText => "[E] USE SURVEY TERMINAL";
        public bool CanInteract => !_isTerminalOpen;

        private void Awake()
        {
            if (surveyPanel != null) surveyPanel.SetActive(false);

            // 버튼 클릭 이벤트를 코드에서 직접 연결 (Inspector 오연결 방지)
            if (yesButton != null) yesButton.onClick.AddListener(() => SubmitAnswer(true));
            if (noButton != null) noButton.onClick.AddListener(() => SubmitAnswer(false));
            if (closeButton != null) closeButton.onClick.AddListener(CloseTerminal);
        }

        public void Interact()
        {
            if (_isTerminalOpen) return;
            OpenTerminal();
        }

        private void OpenTerminal()
        {
            _isTerminalOpen = true;
            _isVerifying = false;

            // 플레이어 이동·시점·플래시·캠코더 입력 잠깐 정지 (글리치 컨트롤러는 유지!)
            SetPlayerControlsActive(false);

            // 마우스 커서 해제 및 표시
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            RefreshTerminalUI();

            if (surveyPanel != null) surveyPanel.SetActive(true);
        }

        public void CloseTerminal()
        {
            if (!_isTerminalOpen || _isVerifying) return;

            _isTerminalOpen = false;
            if (surveyPanel != null) surveyPanel.SetActive(false);

            // 마우스 커서 다시 고정 및 플레이어 조작 복귀
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            SetPlayerControlsActive(true);
        }

        private void RefreshTerminalUI()
        {
            if (questionText != null) questionText.text = currentQuestion;
            if (resultText != null)
            {
                resultText.text = "AWAITING REPORT...";
                resultText.color = Color.white;
            }

            SetButtonsInteractable(true);

            // 캠코더가 최근에 찍은 스냅샷 사진과 대상 불러오기
            Texture2D capturedPhoto = camcorderController != null ? camcorderController.LastCapturedSnapshot : null;
            var recordedAnomaly = camcorderController != null ? camcorderController.LastRecordedAnomaly : null;

            if (capturedPhoto != null && recordedAnomaly != null)
            {
                if (snapshotImage != null)
                {
                    snapshotImage.texture = capturedPhoto;
                    snapshotImage.color = Color.white;
                }

                if (evidenceInfoText != null)
                {
                    evidenceInfoText.text = $"EVIDENCE LOADED: {recordedAnomaly.AnomalyId} ({recordedAnomaly.DisplayName})";
                    evidenceInfoText.color = new Color(0.45f, 1f, 0.6f, 1f);
                }
            }
            else
            {
                if (snapshotImage != null)
                {
                    snapshotImage.texture = null;
                    snapshotImage.color = new Color(0.08f, 0.08f, 0.1f, 1f);
                }

                if (evidenceInfoText != null)
                {
                    evidenceInfoText.text = "NO EVIDENCE SNAPSHOT CAPTURED";
                    evidenceInfoText.color = new Color(1f, 0.65f, 0.25f, 1f);
                }
            }
        }

        private void SubmitAnswer(bool answeredYes)
        {
            if (_isVerifying) return;
            StartCoroutine(VerifyReportRoutine(answeredYes));
        }

        private IEnumerator VerifyReportRoutine(bool answeredYes)
        {
            _isVerifying = true;
            SetButtonsInteractable(false);

            // 1단계: 검증 연출 (VERIFYING...)
            if (resultText != null)
            {
                resultText.color = new Color(0.75f, 0.88f, 1f, 1f);
                resultText.text = "VERIFYING SIGNAL.";
                yield return new WaitForSeconds(0.45f);
                resultText.text = "VERIFYING SIGNAL..";
                yield return new WaitForSeconds(0.45f);
                resultText.text = "VERIFYING SIGNAL...";
                yield return new WaitForSeconds(0.45f);
            }

            // 2단계: 실제 촬영 사실과 플레이어 답변 대조
            bool actuallyRecordedTarget = camcorderController != null
                && camcorderController.LastRecordedAnomaly != null
                && camcorderController.LastRecordedAnomaly.AnomalyId == targetAnomalyId;

            // 진실 판정: 실제로 찍고 YES라고 답했거나, 안 찍고 NO라고 답했을 때
            // (단, 증거 없이 NO만 누르는 꼼수를 막기 위해 여기서는 "찍고 YES"만 완전 검증 통과로 처리)
            bool isTruthVerified = actuallyRecordedTarget && answeredYes;

            if (isTruthVerified)
            {
                TruthCount++;
                if (resultText != null)
                {
                    resultText.text = "VERIFIED // REPORT ACCEPTED";
                    resultText.color = new Color(0.35f, 1f, 0.55f, 1f);
                }

                yield return new WaitForSeconds(1.4f);
                _isVerifying = false;
                CloseTerminal();
            }
            else
            {
                // 거짓 보고 또는 증거 누락 오답 -> 강력한 공포 피드백!
                LieCount++;
                if (resultText != null)
                {
                    resultText.text = actuallyRecordedTarget
                        ? "DISCREPANCY DETECTED // FALSE REPORT"
                        : "VERIFICATION FAILED // MISSING EVIDENCE";
                    resultText.color = new Color(1f, 0.25f, 0.25f, 1f);
                }

                // 화면 글리치 폭발 + 관측실 형광등 3초간 점멸(Strobe) 시작
                if (glitchController != null)
                {
                    glitchController.TriggerGlitchBurst(duration: 1.2f, glitchPeak: 0.95f, noisePeak: 0.65f);
                }
                if (observationLightStrobe != null)
                {
                    observationLightStrobe.TriggerStrobe(duration: 3.0f);
                }

                // 경고 문구 잠깐 보여준 뒤 단말기 강제 종료 -> 깜빡이는 관측실로 바로 내보냄!
                yield return new WaitForSeconds(1.1f);
                _isVerifying = false;
                CloseTerminal();
            }
        }

        private void SetButtonsInteractable(bool state)
        {
            if (yesButton != null) yesButton.interactable = state;
            if (noButton != null) noButton.interactable = state;
            if (closeButton != null) closeButton.interactable = state;
        }

        private void SetPlayerControlsActive(bool active)
        {
            if (bodycamController != null) bodycamController.enabled = active;
            if (camcorderController != null) camcorderController.enabled = active;
            if (flashController != null) flashController.enabled = active;
            if (playerInteractor != null) playerInteractor.enabled = active;
        }
    }
}