using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RecVerify.Audio;
using RecVerify.Core;
using RecVerify.Data;
using RecVerify.Interaction;
using RecVerify.Player;
using RecVerify.VFX;
using UnityEngine.InputSystem;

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
        [SerializeField] private Button choiceCButton;
        [SerializeField] private Button closeButton;

        [Header("등 뒤 3D 소리 재생 좌표 (관측실 북쪽 문 쪽)")]
        [SerializeField] private Vector3 behindSoundWorldPos = new Vector3(0f, 1.35f, 2.3f);

        private bool _isTerminalOpen;
        private bool _isVerifying;

        private int _currentQuestionIndex = 0;
        private int _currentPhotoIndex = -1;
        private int _lastCueShiftIndex = -1;
        private int _lastCueQuestionIndex = -1;

        private SurveyFollowUp _activeFollowUp;
        private bool _lastFollowUpCuePlayed;

        private TextMeshProUGUI _yesLabel;
        private TextMeshProUGUI _noLabel;
        private TextMeshProUGUI _choiceCLabel;

        public int TruthCount { get; private set; }
        public int LieCount { get; private set; }
        public bool IsOpen => _isTerminalOpen;
        public bool IsVerifying => _isVerifying;

        public string PromptText => "[E] 설문 단말기 사용";
        public bool CanInteract => !_isTerminalOpen && (officeViewController == null || !officeViewController.IsInFieldRoam);


        private float _photoScrollCooldown;

        private void Update()
        {
            if (!_isTerminalOpen || _isVerifying || Time.timeScale <= 0f) return;

            if (_photoScrollCooldown > 0f)
                _photoScrollCooldown -= Time.unscaledDeltaTime;

            if (Mouse.current != null && _photoScrollCooldown <= 0f)
            {
                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    ChangePhoto(scrollY > 0f ? -1 : 1);
                    _photoScrollCooldown = 0.14f;
                }
            }
        }
        private void Awake()
        {
            if (surveyPanel != null) surveyPanel.SetActive(false);

            _yesLabel = yesButton != null ? yesButton.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            _noLabel = noButton != null ? noButton.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            _choiceCLabel = choiceCButton != null ? choiceCButton.GetComponentInChildren<TextMeshProUGUI>(true) : null;

            if (yesButton != null) yesButton.onClick.AddListener(() => SubmitChoice(0));
            if (noButton != null) noButton.onClick.AddListener(() => SubmitChoice(1));
            if (choiceCButton != null) choiceCButton.onClick.AddListener(() => SubmitChoice(2));
            if (closeButton != null) closeButton.onClick.AddListener(CloseTerminal);

            if (prevPhotoButton != null) prevPhotoButton.onClick.AddListener(() => ChangePhoto(-1));
            if (nextPhotoButton != null) nextPhotoButton.onClick.AddListener(() => ChangePhoto(1));
        }

        public void Interact()
        {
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

            if (officeViewController == null) SetPlayerControlsActive(false);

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
                SurveyQuestionData q = shift.questions[_currentQuestionIndex];
                if (q.questionType == SurveyQuestionType.Observation)
                {
                    _currentPhotoIndex = camcorderController.FindEvidenceIndex(q.targetAnomalyId);
                    return;
                }
            }

            _currentPhotoIndex = -1;
        }

        private void ChangePhoto(int delta)
        {
            if (camcorderController == null) return;
            int count = camcorderController.CapturedEvidences.Count;
            if (count == 0) return;

            if (_currentPhotoIndex < 0)
                _currentPhotoIndex = delta > 0 ? 0 : count - 1;
            else
                _currentPhotoIndex = (_currentPhotoIndex + delta + count) % count;

            RefreshPhotoViewer();
            HorrorAudioManager.Instance?.PlayTerminalBeep(1.2f);
        }

        private void RefreshTerminalUI()
        {
            if (shiftManager == null || shiftManager.IsAllShiftsCompleted || shiftManager.CurrentShift == null)
            {
                RefreshPhotoViewer();
                if (headerText != null) headerText.text = "관측 단말기 // 대기 모드";
                if (questionText != null) questionText.text = $"모든 근무가 완료되었습니다.\n정확한 보고: {TruthCount}건  |  불일치: {LieCount}건";
                if (resultText != null)
                {
                    resultText.text = "응답 대기 중...";
                    resultText.color = Color.white;
                }
                SetAnswerButtonsInteractable(false);
                if (yesButton != null) yesButton.gameObject.SetActive(true);
                if (noButton != null) noButton.gameObject.SetActive(true);
                if (choiceCButton != null) choiceCButton.gameObject.SetActive(false);
                if (closeButton != null) closeButton.interactable = true;
                return;
            }

            ShiftData shift = shiftManager.CurrentShift;
            if (_currentQuestionIndex >= shift.questions.Count) _currentQuestionIndex = 0;

            // 진행 중인 꼬리질문이 있으면 먼저 출력 (창을 닫았다 다시 열어도 이어짐)
            if (_activeFollowUp != null)
            {
                RefreshFollowUpUI(shift, _activeFollowUp);
                return;
            }

            SurveyQuestionData q = shift.questions[_currentQuestionIndex];

            if (headerText != null)
            {
                string typeTag = q.questionType == SurveyQuestionType.Observation ? "관측 검증" : "심리 · 상태 확인";
                headerText.text = $"{shift.shiftTitle} ({shift.daySubtitle})  —  {typeTag}  [{_currentQuestionIndex + 1} / {shift.questions.Count}]";
            }

            if (questionText != null)
            {
                questionText.text = DayAnswerLog.Instance != null
                    ? DayAnswerLog.Instance.FormatQuestionText(q.questionText)
                    : q.questionText;
            }

            if (yesButton != null) yesButton.gameObject.SetActive(true);
            if (noButton != null) noButton.gameObject.SetActive(true);

            if (q.questionType == SurveyQuestionType.Observation)
            {
                if (_yesLabel != null) _yesLabel.text = "예 (YES)";
                if (_noLabel != null) _noLabel.text = "아니오 (NO)";
                if (choiceCButton != null) choiceCButton.gameObject.SetActive(false);
            }
            else
            {
                if (_yesLabel != null) _yesLabel.text = string.IsNullOrEmpty(q.choiceA) ? "예" : q.choiceA;
                if (_noLabel != null) _noLabel.text = string.IsNullOrEmpty(q.choiceB) ? "아니오" : q.choiceB;

                bool hasC = !string.IsNullOrWhiteSpace(q.choiceC);
                if (choiceCButton != null) choiceCButton.gameObject.SetActive(hasC);
                if (hasC && _choiceCLabel != null) _choiceCLabel.text = q.choiceC;
            }

            RefreshPhotoViewer(q);

            if (resultText != null)
            {
                resultText.text = q.questionType == SurveyQuestionType.LookBehindCheck
                    ? "응답 대기 중... ([3] 키로 뒤를 확인할 수 있습니다)"
                    : "응답 대기 중...";
                resultText.color = Color.white;
            }

            SetAnswerButtonsInteractable(true);
            if (closeButton != null) closeButton.interactable = true;

            TriggerQuestionAudioCueOnce(q);
        }

        private void RefreshFollowUpUI(ShiftData shift, SurveyFollowUp fu)
        {
            if (headerText != null)
            {
                headerText.text = $"{shift.shiftTitle} ({shift.daySubtitle})  —  추가 확인  [{_currentQuestionIndex + 1} / {shift.questions.Count}]";
            }

            if (questionText != null)
            {
                questionText.text = DayAnswerLog.Instance != null
                    ? DayAnswerLog.Instance.FormatQuestionText(fu.promptText)
                    : fu.promptText;
            }

            bool hasA = !string.IsNullOrWhiteSpace(fu.choiceA);
            bool hasB = !string.IsNullOrWhiteSpace(fu.choiceB);
            bool hasC = !string.IsNullOrWhiteSpace(fu.choiceC);

            if (!hasA && !hasB && !hasC)
            {
                if (yesButton != null) yesButton.gameObject.SetActive(true);
                if (noButton != null) noButton.gameObject.SetActive(true);
                if (choiceCButton != null) choiceCButton.gameObject.SetActive(false);
                if (_yesLabel != null) _yesLabel.text = "예";
                if (_noLabel != null) _noLabel.text = "아니오";
            }
            else
            {
                if (yesButton != null) yesButton.gameObject.SetActive(hasA);
                if (hasA && _yesLabel != null) _yesLabel.text = fu.choiceA;

                if (noButton != null) noButton.gameObject.SetActive(hasB);
                if (hasB && _noLabel != null) _noLabel.text = fu.choiceB;

                if (choiceCButton != null) choiceCButton.gameObject.SetActive(hasC);
                if (hasC && _choiceCLabel != null) _choiceCLabel.text = fu.choiceC;
            }

            if (resultText != null)
            {
                resultText.text = "추가 응답 대기 중...";
                resultText.color = new Color(0.84f, 0.90f, 1f, 1f);
            }

            SetAnswerButtonsInteractable(true);
            if (closeButton != null) closeButton.interactable = true;

            if (!_lastFollowUpCuePlayed)
            {
                _lastFollowUpCuePlayed = true;
                if (fu.triggerUneasyGlitch)
                {
                    glitchController?.TriggerGlitchBurst(duration: 0.22f, glitchPeak: 0.36f, noisePeak: 0.24f);
                }
                if (fu.behindSoundCue != BehindSoundCue.None)
                {
                    StartCoroutine(DelayedBehindSoundRoutine(fu.behindSoundCue));
                }
                else
                {
                    HorrorAudioManager.Instance?.PlayTerminalBeep(0.68f);
                }
            }
        }

        private void TriggerQuestionAudioCueOnce(SurveyQuestionData q)
        {
            if (q == null || q.behindSoundCue == BehindSoundCue.None) return;

            int shiftIdx = shiftManager != null ? shiftManager.CurrentShiftIndex : 0;
            if (_lastCueShiftIndex == shiftIdx && _lastCueQuestionIndex == _currentQuestionIndex) return;

            _lastCueShiftIndex = shiftIdx;
            _lastCueQuestionIndex = _currentQuestionIndex;
            StartCoroutine(DelayedBehindSoundRoutine(q.behindSoundCue));
        }

        private IEnumerator DelayedBehindSoundRoutine(BehindSoundCue cue)
        {
            yield return new WaitForSeconds(0.45f);
            bool isKnock = cue == BehindSoundCue.Knock;
            HorrorAudioManager.Instance?.PlayBehindSound3D(behindSoundWorldPos, isKnock);
            glitchController?.TriggerGlitchBurst(duration: 0.25f, glitchPeak: 0.35f, noisePeak: 0.25f);
        }

        private void RefreshPhotoViewer(SurveyQuestionData activeQuestion = null)
        {
            if (activeQuestion != null && activeQuestion.showCorruptedPastPhoto
                && shiftManager != null && shiftManager.ArchivedPastPhoto != null)
            {
                if (snapshotImage != null)
                {
                    snapshotImage.texture = shiftManager.ArchivedPastPhoto;
                    snapshotImage.color = new Color(0.88f, 0.42f, 0.42f, 1f);
                }
                if (evidenceInfoText != null)
                {
                    evidenceInfoText.text = "과거 기록 사진 // 데이터 손상됨";
                    evidenceInfoText.color = new Color(1f, 0.32f, 0.32f, 1f);
                }
                if (prevPhotoButton != null) prevPhotoButton.interactable = false;
                if (nextPhotoButton != null) nextPhotoButton.interactable = false;
                glitchController?.TriggerGlitchBurst(duration: 0.35f, glitchPeak: 0.55f, noisePeak: 0.35f);
                return;
            }

            var evidences = camcorderController != null ? camcorderController.CapturedEvidences : null;
            int count = evidences != null ? evidences.Count : 0;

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
                    evidenceInfoText.text = $"사진 [{_currentPhotoIndex + 1}/{count}]  {current.AnomalyId} ({current.DisplayName})";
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
                        ? $"일치하는 증거 사진 없음  (보관 {count}장 — 휠 / 이전·다음)"
                        : "촬영된 증거 사진 없음 [0/0]";
                    evidenceInfoText.color = new Color(1f, 0.65f, 0.25f, 1f);
                }
            }
        }

        private void SubmitChoice(int choiceIndex)
        {
            if (_isVerifying || shiftManager == null || shiftManager.CurrentShift == null) return;
            StartCoroutine(VerifyReportRoutine(choiceIndex));
        }

        private IEnumerator VerifyReportRoutine(int choiceIndex)
        {
            _isVerifying = true;
            SetAnswerButtonsInteractable(false);
            if (closeButton != null) closeButton.interactable = false;

            ShiftData shift = shiftManager.CurrentShift;

            // ===== 꼬리질문 응답 처리 =====
            if (_activeFollowUp != null)
            {
                SurveyFollowUp fu = _activeFollowUp;
                string pickedFu = fu.GetChoice(choiceIndex);
                if (string.IsNullOrEmpty(pickedFu)) pickedFu = choiceIndex == 0 ? "예" : "아니오";

                DayAnswerLog.Instance?.RecordPersonalAnswer(fu.followUpAnswerKey, pickedFu);

                string reaction = fu.GetReaction(choiceIndex);
                if (resultText != null)
                {
                    resultText.text = string.IsNullOrWhiteSpace(reaction)
                        ? $"기록됨 // \"{pickedFu}\""
                        : reaction;
                    resultText.color = fu.scareOnPick
                        ? new Color(1f, 0.36f, 0.36f, 1f)
                        : new Color(0.68f, 0.86f, 1f, 1f);
                }

                if (fu.scareOnPick)
                {
                    HorrorAudioManager.Instance?.PlayTerminalResult(false);
                    glitchController?.TriggerGlitchBurst(duration: 0.45f, glitchPeak: 0.72f, noisePeak: 0.45f);
                }
                else
                {
                    HorrorAudioManager.Instance?.PlayTerminalBeep(0.84f);
                }

                yield return new WaitForSeconds(string.IsNullOrWhiteSpace(reaction) ? 0.55f : 0.95f);

                _activeFollowUp = null;
                _lastFollowUpCuePlayed = false;

                yield return StartCoroutine(AdvanceToNextQuestionOrShiftRoutine(shift));
                yield break;
            }

            SurveyQuestionData q = shift.questions[_currentQuestionIndex];

            if (q.questionType != SurveyQuestionType.PersonalChoice && resultText != null)
            {
                resultText.color = new Color(0.75f, 0.88f, 1f, 1f);
                resultText.text = "신호 검증 중.";
                yield return new WaitForSeconds(0.28f);
                resultText.text = "신호 검증 중..";
                yield return new WaitForSeconds(0.28f);
                resultText.text = "신호 검증 중...";
                yield return new WaitForSeconds(0.28f);
            }

            // ===== 유형 A: 관측 검증 =====
            if (q.questionType == SurveyQuestionType.Observation)
            {
                bool answeredYes = (choiceIndex == 0);
                bool hasPhoto = camcorderController != null && camcorderController.HasRecordedAnomaly(q.targetAnomalyId);

                if (q.anomalyExistsInShift && answeredYes && !hasPhoto)
                {
                    if (resultText != null)
                    {
                        resultText.text = "증거 사진 누락 // 현장에서 3초 녹화 후 다시 보고하십시오";
                        resultText.color = new Color(1f, 0.65f, 0.2f, 1f);
                    }

                    HorrorAudioManager.Instance?.PlayTerminalResult(false);
                    TriggerPenaltyVFX(glitchDuration: 0.7f, strobeDuration: 1.8f);
                    yield return new WaitForSeconds(1.4f);

                    _isVerifying = false;
                    CloseTerminal();
                    yield break;
                }

                bool isTruth = (q.anomalyExistsInShift && answeredYes && hasPhoto)
                            || (!q.anomalyExistsInShift && !answeredYes);

                if (isTruth)
                {
                    TruthCount++;
                    HorrorAudioManager.Instance?.PlayTerminalResult(true);
                    if (resultText != null)
                    {
                        resultText.text = q.anomalyExistsInShift
                            ? "검증 완료 // 증거 사진 일치"
                            : "검증 완료 // 정상 구역 확인";
                        resultText.color = new Color(0.35f, 1f, 0.55f, 1f);
                    }
                    yield return new WaitForSeconds(0.95f);
                }
                else
                {
                    LieCount++;
                    HorrorAudioManager.Instance?.PlayTerminalResult(false);
                    if (resultText != null)
                    {
                        resultText.text = q.anomalyExistsInShift
                            ? "불일치 감지 // 허위 은폐 보고"
                            : "불일치 감지 // 허위 이상 보고";
                        resultText.color = new Color(1f, 0.25f, 0.25f, 1f);
                    }

                    TriggerPenaltyVFX(glitchDuration: 1.2f, strobeDuration: 3.0f);
                    yield return new WaitForSeconds(1.25f);
                }
            }
            // ===== 유형 B(행동): 실제 뒤돌아보기 수행 여부 감지 =====
            else if (q.questionType == SurveyQuestionType.LookBehindCheck)
            {
                bool actuallyLooked = DayAnswerLog.Instance != null && DayAnswerLog.Instance.LookedBehindForCurrentQuestion;
                bool claimedLooked = (choiceIndex == 0);
                DayAnswerLog.Instance?.SetLookBehindCheckResult(actuallyLooked);

                if (claimedLooked && !actuallyLooked)
                {
                    LieCount++;
                    HorrorAudioManager.Instance?.PlayTerminalResult(false);
                    if (resultText != null)
                    {
                        resultText.text = "거짓 응답 감지 // 당신은 뒤를 돌아보지 않았습니다.";
                        resultText.color = new Color(1f, 0.25f, 0.25f, 1f);
                    }
                    TriggerPenaltyVFX(glitchDuration: 1.1f, strobeDuration: 2.5f);
                }
                else if (actuallyLooked)
                {
                    HorrorAudioManager.Instance?.PlayTerminalResult(true);
                    if (resultText != null)
                    {
                        resultText.text = "행동 기록됨 // 등 뒤 시선 확인 완료.";
                        resultText.color = new Color(0.65f, 0.85f, 1f, 1f);
                    }
                }
                else
                {
                    HorrorAudioManager.Instance?.PlayTerminalBeep(0.65f);
                    if (resultText != null)
                    {
                        resultText.text = "기록됨 // 보지 않는 편이 나을 수도 있습니다.";
                        resultText.color = new Color(1f, 0.65f, 0.25f, 1f);
                    }
                    glitchController?.TriggerGlitchBurst(duration: 0.4f, glitchPeak: 0.45f, noisePeak: 0.3f);
                }

                yield return new WaitForSeconds(1.1f);
            }
            // ===== 유형 B/C: 일상 · 개인 · 기억 콜백 다지선다 =====
            else
            {
                string picked = choiceIndex == 0 ? q.choiceA : (choiceIndex == 1 ? q.choiceB : q.choiceC);
                DayAnswerLog.Instance?.RecordPersonalAnswer(q.answerKey, picked);

                HorrorAudioManager.Instance?.PlayTerminalBeep(0.92f);
                if (resultText != null)
                {
                    resultText.text = $"응답 기록 완료 // \"{picked}\"";
                    resultText.color = new Color(0.68f, 0.86f, 1f, 1f);
                }
                yield return new WaitForSeconds(0.45f);
            }

            // 선택한 답에 꼬리질문이 있으면 다음 문항으로 넘기지 않고 즉시 추가 질문 표시
            SurveyFollowUp followUp = q.GetFollowUp(choiceIndex);
            if (followUp != null)
            {
                _activeFollowUp = followUp;
                _lastFollowUpCuePlayed = false;
                _isVerifying = false;
                RefreshTerminalUI();
                yield break;
            }

            yield return StartCoroutine(AdvanceToNextQuestionOrShiftRoutine(shift));
        }

        private IEnumerator AdvanceToNextQuestionOrShiftRoutine(ShiftData shift)
        {
            DayAnswerLog.Instance?.ResetQuestionLookBehindFlag();
            _currentQuestionIndex++;

            if (_currentQuestionIndex < shift.questions.Count)
            {
                _isVerifying = false;
                SelectBestInitialPhoto();
                RefreshTerminalUI();
            }
            else
            {
                if (resultText != null)
                {
                    resultText.text = $"{shift.shiftTitle} 보고 완료 // 다음 근무 일차로 전환합니다...";
                    resultText.color = new Color(0.6f, 0.85f, 1f, 1f);
                }
                yield return new WaitForSeconds(1.3f);

                _currentQuestionIndex = 0;
                _lastCueShiftIndex = -1;
                _lastCueQuestionIndex = -1;
                _activeFollowUp = null;
                _lastFollowUpCuePlayed = false;

                _isVerifying = false;

                if (shiftManager.CurrentShiftIndex + 1 >= shiftManager.TotalShifts)
                {
                    _isTerminalOpen = false;
                    if (surveyPanel != null) surveyPanel.SetActive(false);
                    shiftManager.AdvanceToNextShift();
                }
                else
                {
                    CloseTerminal();
                    shiftManager.AdvanceToNextShift();
                }
            }
        }

        private void TriggerPenaltyVFX(float glitchDuration, float strobeDuration)
        {
            glitchController?.TriggerGlitchBurst(duration: glitchDuration, glitchPeak: 0.95f, noisePeak: 0.65f);
            observationLightStrobe?.TriggerStrobe(duration: strobeDuration);
        }

        private void SetAnswerButtonsInteractable(bool state)
        {
            if (yesButton != null) yesButton.interactable = state;
            if (noButton != null) noButton.interactable = state;
            if (choiceCButton != null) choiceCButton.interactable = state;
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