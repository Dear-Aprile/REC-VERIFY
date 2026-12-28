using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RecVerify.Core;
using RecVerify.Data;
using RecVerify.Interaction;
using RecVerify.Player;
using RecVerify.VFX;
using RecVerify.Audio;

namespace RecVerify.Survey
{
    public class SurveyTerminal : MonoBehaviour, IInteractable
    {
        [Header("매니저 & 플레이어/VFX 연결")]
        [SerializeField] private ShiftManager shiftManager;
        [SerializeField] private FirstPersonBodycamController bodycamController;
        [SerializeField] private CamcorderController camcorderController;
        [SerializeField] private BodycamFlashController flashController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private BodycamGlitchController glitchController;
        [SerializeField] private LightStrobeController observationLightStrobe;
        [SerializeField] private OfficeViewController officeViewController;

        [Header("설문 UI 연결 (Survey_Panel 하위)")]
        [SerializeField] private GameObject surveyPanel;
        [SerializeField] private TextMeshProUGUI headerText;
        [SerializeField] private RawImage snapshotImage;
        [SerializeField] private TextMeshProUGUI evidenceInfoText;
        [SerializeField] private Button prevPhotoButton;
        [SerializeField] private Button nextPhotoButton;
        [SerializeField] private TextMeshProUGUI questionText;
        [SerializeField] private TextMeshProUGUI resultText;
        [SerializeField] private Button yesButton;
        [SerializeField] private Button noButton;
        [SerializeField] private Button closeButton;

        private bool _isTerminalOpen;
        private bool _isVerifying;

        private int _currentQuestionIndex = 0;
        private int _currentPhotoIndex = 0;

        public int TruthCount { get; private set; }
        public int LieCount { get; private set; }

        public string PromptText => "[E] USE SURVEY TERMINAL";
        public bool CanInteract => !_isTerminalOpen && (officeViewController == null || !officeViewController.IsInFieldRoam);

        public bool IsOpen => _isTerminalOpen;
        public bool IsVerifying => _isVerifying;

        private void Awake()
        {
            if (surveyPanel != null) surveyPanel.SetActive(false);

            if (yesButton != null) yesButton.onClick.AddListener(() => SubmitAnswer(true));
            if (noButton != null) noButton.onClick.AddListener(() => SubmitAnswer(false));
            if (closeButton != null) closeButton.onClick.AddListener(CloseTerminal);

            if (prevPhotoButton != null) prevPhotoButton.onClick.AddListener(() => ChangePhoto(-1));
            if (nextPhotoButton != null) nextPhotoButton.onClick.AddListener(() => ChangePhoto(1));
        }

        public void Interact()
        {
            // 자유 이동 중 단말기에 E를 누르면 자동으로 착석 + 설문 모니터로 진입
            if (officeViewController != null && officeViewController.IsInFieldRoam)
            {
                officeViewController.SwitchToView(OfficeViewMode.SurveyMonitor);
                return;
            }

            if (_isTerminalOpen) return;
            OpenTerminal();
        }
        public void OpenFromOfficeView()
        {
            if (_isTerminalOpen) return;
            OpenTerminal();
        }
        public void CloseFromOfficeView()
        {
            if (!_isTerminalOpen || _isVerifying) return;
            _isTerminalOpen = false;
            if (surveyPanel != null) surveyPanel.SetActive(false);
            HorrorAudioManager.Instance?.PlayTerminalBeep(0.8f);
        }

        private void OpenTerminal()
        {
            _isTerminalOpen = true;
            _isVerifying = false;

            if (officeViewController == null)
            {
                SetPlayerControlsActive(false);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            SelectBestInitialPhoto();
            RefreshTerminalUI();
            HorrorAudioManager.Instance?.PlayTerminalBeep(1.0f);

            if (surveyPanel != null) surveyPanel.SetActive(true);
        }

        public void CloseTerminal()
        {
            if (!_isTerminalOpen || _isVerifying) return;

            // OfficeViewController 사용 중이면 닫을 때 바로 걷기 모드가 아니라 책상 기본 시점으로 복귀
            if (officeViewController != null)
            {
                officeViewController.SwitchToView(OfficeViewMode.DeskHub);
                return;
            }

            _isTerminalOpen = false;
            if (surveyPanel != null) surveyPanel.SetActive(false);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            SetPlayerControlsActive(true);
            HorrorAudioManager.Instance?.PlayTerminalBeep(0.8f);
        }

        private void SelectBestInitialPhoto()
        {
            if (camcorderController == null || camcorderController.CapturedEvidences.Count == 0)
            {
                _currentPhotoIndex = -1;
                return;
            }

            ShiftData shift = shiftManager != null ? shiftManager.CurrentShift : null;
            if (shift != null && _currentQuestionIndex < shift.questions.Count)
            {
                string targetId = shift.questions[_currentQuestionIndex].targetAnomalyId;
                // 일치하는 사진이 있으면 자동 선택, 없으면 -1(빈 화면)로 두어 엉뚱한 사진 방지
                _currentPhotoIndex = camcorderController.FindEvidenceIndex(targetId);
                return;
            }

            _currentPhotoIndex = -1;
        }

        private void ChangePhoto(int delta)
        {
            if (camcorderController == null) return;
            int count = camcorderController.CapturedEvidences.Count;
            if (count == 0) return;

            if (_currentPhotoIndex < 0)
            {
                _currentPhotoIndex = delta > 0 ? 0 : count - 1;
            }
            else
            {
                _currentPhotoIndex = (_currentPhotoIndex + delta + count) % count;
            }
            RefreshPhotoViewer();
        }

        private void RefreshTerminalUI()
        {
            HorrorAudioManager.Instance?.PlayTerminalBeep(1.0f);

            RefreshPhotoViewer();

            if (shiftManager == null || shiftManager.IsAllShiftsCompleted || shiftManager.CurrentShift == null)
            {
                if (headerText != null) headerText.text = "OBSERVATION TERMINAL // STANDBY";
                if (questionText != null) questionText.text = $"ALL SHIFTS COMPLETED.\nTRUTH REPORTS: {TruthCount}  |  DISCREPANCIES: {LieCount}";
                if (resultText != null)
                {
                    resultText.text = "DUTY FINISHED";
                    resultText.color = new Color(0.45f, 1f, 0.6f, 1f);
                }
                SetAnswerButtonsInteractable(false);
                if (closeButton != null) closeButton.interactable = true;
                return;
            }

            ShiftData shift = shiftManager.CurrentShift;
            if (_currentQuestionIndex >= shift.questions.Count)
            {
                _currentQuestionIndex = 0;
            }

            SurveyQuestionData q = shift.questions[_currentQuestionIndex];

            if (headerText != null)
            {
                headerText.text = $"TERMINAL // {shift.shiftTitle}  —  QUESTION {_currentQuestionIndex + 1} / {shift.questions.Count}";
            }

            if (questionText != null) questionText.text = q.questionText;

            if (resultText != null)
            {
                resultText.text = "AWAITING REPORT...";
                resultText.color = Color.white;
            }

            SetAnswerButtonsInteractable(true);
            if (closeButton != null) closeButton.interactable = true;
        }

        private void RefreshPhotoViewer()
        {
            HorrorAudioManager.Instance?.PlayTerminalBeep(1.2f);

            var evidences = camcorderController != null ? camcorderController.CapturedEvidences : null;
            int count = evidences != null ? evidences.Count : 0;

            // 사진이 1장이라도 있으면 언제든 넘겨서 확인 가능
            bool canBrowse = count > 0;
            if (prevPhotoButton != null) prevPhotoButton.interactable = canBrowse;
            if (nextPhotoButton != null) nextPhotoButton.interactable = canBrowse;

            if (count > 0 && _currentPhotoIndex >= 0 && _currentPhotoIndex < count)
            {
                CapturedEvidence current = evidences[_currentPhotoIndex];

                if (snapshotImage != null)
                {
                    snapshotImage.texture = current.Snapshot;
                    snapshotImage.color = Color.white;
                }

                if (evidenceInfoText != null)
                {
                    evidenceInfoText.text = $"PHOTO [{_currentPhotoIndex + 1}/{count}]  {current.AnomalyId} ({current.DisplayName})";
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
                    evidenceInfoText.text = count > 0
                        ? $"NO MATCHING PHOTO  (ALBUM: {count} — USE < PREV / NEXT >)"
                        : "NO EVIDENCE PHOTOS CAPTURED [0/0]";
                    evidenceInfoText.color = new Color(1f, 0.65f, 0.25f, 1f);
                }
            }
        }

        private void SubmitAnswer(bool answeredYes)
        {
            if (_isVerifying || shiftManager == null || shiftManager.CurrentShift == null) return;
            StartCoroutine(VerifyReportRoutine(answeredYes));
        }

        private IEnumerator VerifyReportRoutine(bool answeredYes)
        {
            _isVerifying = true;
            SetAnswerButtonsInteractable(false);
            if (closeButton != null) closeButton.interactable = false;

            if (resultText != null)
            {
                resultText.color = new Color(0.75f, 0.88f, 1f, 1f);
                resultText.text = "VERIFYING SIGNAL.";
                yield return new WaitForSeconds(0.35f);
                resultText.text = "VERIFYING SIGNAL..";
                yield return new WaitForSeconds(0.35f);
                resultText.text = "VERIFYING SIGNAL...";
                yield return new WaitForSeconds(0.35f);
            }

            ShiftData shift = shiftManager.CurrentShift;
            SurveyQuestionData q = shift.questions[_currentQuestionIndex];
            bool hasPhoto = camcorderController != null && camcorderController.HasRecordedAnomaly(q.targetAnomalyId);

            // 케이스 1: 실제로 존재하는 이상 현상에 YES라고 했지만, 증거 사진을 안 찍어온 경우 -> 다시 찍어오게 퇴장
            if (q.anomalyExistsInShift && answeredYes && !hasPhoto)
            {
                if (resultText != null)
                {
                    HorrorAudioManager.Instance?.PlayTerminalResult(false);

                    resultText.text = "MISSING PHOTO EVIDENCE // RECORD IT FIRST";
                    resultText.color = new Color(1f, 0.65f, 0.2f, 1f);
                }

                TriggerPenaltyVFX(glitchDuration: 0.7f, strobeDuration: 1.8f);
                yield return new WaitForSeconds(1.3f);

                _isVerifying = false;
                CloseTerminal();
                yield break;
            }

            // 케이스 2: 진실 판정 (있으면 사진+YES / 없으면 NO)
            bool isTruth = (q.anomalyExistsInShift && answeredYes && hasPhoto)
                        || (!q.anomalyExistsInShift && !answeredYes);

            if (isTruth)
            {
                TruthCount++;

                HorrorAudioManager.Instance?.PlayTerminalResult(true);
                if (resultText != null)
                {
                    resultText.text = q.anomalyExistsInShift
                        ? "VERIFIED // EVIDENCE MATCHED"
                        : "VERIFIED // ZONE CONFIRMED CLEAR";
                    resultText.color = new Color(0.35f, 1f, 0.55f, 1f);
                }
                yield return new WaitForSeconds(1.1f);
            }
            else
            {
                // 케이스 3: 거짓 보고(있는 걸 NO / 없는 걸 YES) -> 강력한 공포 피드백!
                LieCount++;
                HorrorAudioManager.Instance?.PlayTerminalResult(false);
                if (resultText != null)
                {
                    resultText.text = q.anomalyExistsInShift
                        ? "DISCREPANCY DETECTED // FALSE DENIAL"
                        : "DISCREPANCY DETECTED // FALSE ALARM";
                    resultText.color = new Color(1f, 0.25f, 0.25f, 1f);
                }

                TriggerPenaltyVFX(glitchDuration: 1.2f, strobeDuration: 3.0f);
                yield return new WaitForSeconds(1.3f);
            }

            // 다음 질문으로 넘어가기
            _currentQuestionIndex++;

            if (_currentQuestionIndex < shift.questions.Count)
            {
                // 아직 이번 교대 질문이 남았으면 바로 다음 질문 표시
                _isVerifying = false;
                SelectBestInitialPhoto();
                RefreshTerminalUI();
            }
            else
            {
                // 이번 교대 모든 질문 완료 -> 다음 교대(Shift)로 자동 전환!
                if (resultText != null)
                {
                    resultText.text = $"{shift.shiftTitle} COMPLETE // ADVANCING SHIFT...";
                    resultText.color = new Color(0.6f, 0.85f, 1f, 1f);
                }
                yield return new WaitForSeconds(1.6f);

                _currentQuestionIndex = 0;
                shiftManager.AdvanceToNextShift();

                _currentQuestionIndex = 0;
                shiftManager.AdvanceToNextShift();

                _isVerifying = false;
                if (shiftManager.IsAllShiftsCompleted)
                {
                    _isTerminalOpen = false;
                    if (surveyPanel != null) surveyPanel.SetActive(false);
                    SetPlayerControlsActive(false);
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                else
                {
                    CloseTerminal();
                }

                _isVerifying = false;
                CloseTerminal();
            }
        }

        private void TriggerPenaltyVFX(float glitchDuration, float strobeDuration)
        {
            if (glitchController != null)
            {
                glitchController.TriggerGlitchBurst(duration: glitchDuration, glitchPeak: 0.95f, noisePeak: 0.65f);
            }
            if (observationLightStrobe != null)
            {
                observationLightStrobe.TriggerStrobe(duration: strobeDuration);
            }
        }

        private void SetAnswerButtonsInteractable(bool state)
        {
            if (yesButton != null) yesButton.interactable = state;
            if (noButton != null) noButton.interactable = state;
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