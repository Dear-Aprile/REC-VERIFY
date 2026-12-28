using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;

namespace RecVerify.VFX
{
    public class BodycamFlashController : MonoBehaviour
    {
        [Header("필수 연결 오브젝트")]
        [SerializeField] private Light flashLight;
        [SerializeField] private Volume globalVolume;

        [Header("플래시 라이트 설정")]
        [Tooltip("플래시가 터지는 순간의 최대 광량")]
        [SerializeField] private float peakLightIntensity = 140f;
        [Tooltip("플래시 재사용 대기 시간(초)")]
        [SerializeField] private float cooldownDuration = 3.5f;

        [Header("섬광 타이밍 설정 (초)")]
        [Tooltip("최대 밝기까지 치솟는 시간 (짧을수록 강렬함)")]
        [SerializeField] private float flashRiseTime = 0.04f;
        [Tooltip("최대 밝기가 유지되는 찰나의 시간")]
        [SerializeField] private float flashHoldTime = 0.08f;
        [Tooltip("빛이 꺼지고 눈부심/노이즈가 정상으로 복구되는 시간")]
        [SerializeField] private float flashRecoveryTime = 0.85f;

        [Header("포스트 프로세싱 피크 수치")]
        [SerializeField] private float peakExposure = 2.8f;
        [Tooltip("섬광 직후 잠깐 어두워지는 '눈부심 암순응' 효과 (음수)")]
        [SerializeField] private float blindDipExposure = -0.55f;
        [SerializeField] private float peakBloomIntensity = 4.2f;
        [SerializeField] private float peakChromaticAberration = 0.85f;
        [SerializeField] private float peakFilmGrain = 1.0f;

        [Header("접근성 설정 (추후 Settings 메뉴와 연동)")]
        [Range(0.25f, 1.0f)]
        [Tooltip("1.0 = 강함(기본), 0.6 = 보통, 0.3 = 광과민성 완화")]
        [SerializeField] private float flashIntensityMultiplier = 1.0f;

        [SerializeField] private BodycamGlitchController glitchController;

        private GameInputActions _input;

        // 런타임 Volume 프로필에서 가져온 오버라이드 참조
        private ColorAdjustments _colorAdjustments;
        private Bloom _bloom;
        private ChromaticAberration _chromaticAberration;
        private FilmGrain _filmGrain;

        // 복귀 기준이 될 원래(평상시) 수치 저장
        private float _baseExposure;
        private float _baseBloom;
        private float _baseChromatic;
        private float _baseGrain;

        private float _cooldownTimer;
        private Coroutine _flashCoroutine;

        // 추후 바디캠 HUD(충전 바)에서 읽어갈 프로퍼티
        public float CooldownProgress => Mathf.Clamp01(1f - (_cooldownTimer / cooldownDuration));
        public bool IsReady => _cooldownTimer <= 0f;

        // 플래시가 터질 때 위치·방향·사거리·각도를 전파 (은신 이상 현상들이 수신)
        public static event Action<Vector3, Vector3, float, float> OnFlashFired;

        private void Awake()
        {
            _input = new GameInputActions();
            CacheVolumeOverrides();

            if (flashLight != null)
            {
                flashLight.intensity = 0f;
                flashLight.enabled = false;
            }
        }

        private void CacheVolumeOverrides()
        {
            if (globalVolume == null || globalVolume.profile == null)
            {
                Debug.LogWarning("[BodycamFlashController] Global Volume 또는 Profile이 연결되지 않았습니다.");
                return;
            }

            // globalVolume.profile을 참조하면 런타임 전용 복사본이 생성되어 원본 에셋을 덮어쓰지 않음
            if (globalVolume.profile.TryGet(out _colorAdjustments))
            {
                _colorAdjustments.postExposure.overrideState = true;
                _baseExposure = _colorAdjustments.postExposure.value;
            }

            if (globalVolume.profile.TryGet(out _bloom))
            {
                _bloom.intensity.overrideState = true;
                _baseBloom = _bloom.intensity.value;
            }

            if (globalVolume.profile.TryGet(out _chromaticAberration))
            {
                _chromaticAberration.intensity.overrideState = true;
                _baseChromatic = _chromaticAberration.intensity.value;
            }

            if (globalVolume.profile.TryGet(out _filmGrain))
            {
                _filmGrain.intensity.overrideState = true;
                _baseGrain = _filmGrain.intensity.value;
            }
        }

        private void OnEnable()
        {
            _input.Player.Enable();
            _input.Player.Flash.performed += OnFlashPerformed;
        }

        private void OnDisable()
        {
            _input.Player.Flash.performed -= OnFlashPerformed;
            _input.Player.Disable();
            ResetVFXToBase();
        }

        private void OnDestroy()
        {
            _input.Dispose();
        }

        private void Update()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
            }
        }

        private void OnFlashPerformed(InputAction.CallbackContext context)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            if (!IsReady) return;

            _cooldownTimer = cooldownDuration;

            if (_flashCoroutine != null)
            {
                StopCoroutine(_flashCoroutine);
            }

            if (glitchController != null)
            {
                glitchController.TriggerGlitchBurst(duration: 0.28f, glitchPeak: 0.45f, noisePeak: 0.35f);
            }

            _flashCoroutine = StartCoroutine(FlashSequenceRoutine());
        }

        private IEnumerator FlashSequenceRoutine()
        {
            float mult = flashIntensityMultiplier;

            float targetPeakLight = peakLightIntensity * mult;
            float targetPeakExposure = Mathf.Lerp(_baseExposure, peakExposure, mult);
            float targetPeakBloom = Mathf.Lerp(_baseBloom, peakBloomIntensity, mult);
            float targetPeakChromatic = Mathf.Lerp(_baseChromatic, peakChromaticAberration, mult);
            float targetPeakGrain = Mathf.Lerp(_baseGrain, peakFilmGrain, mult);
            float targetBlindDip = Mathf.Lerp(_baseExposure, blindDipExposure, mult);

            if (flashLight != null)
            {
                OnFlashFired?.Invoke(
                    flashLight.transform.position,
                    flashLight.transform.forward,
                    flashLight.range,
                    flashLight.spotAngle
                );
            }

            // 1단계: 급격한 섬광 폭발 (Rise)
            float elapsed = 0f;
            while (elapsed < flashRiseTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / flashRiseTime);
                ApplyFlashState(
                    Mathf.Lerp(0f, targetPeakLight, t),
                    Mathf.Lerp(_baseExposure, targetPeakExposure, t),
                    Mathf.Lerp(_baseBloom, targetPeakBloom, t),
                    Mathf.Lerp(_baseChromatic, targetPeakChromatic, t),
                    Mathf.Lerp(_baseGrain, targetPeakGrain, t)
                );
                yield return null;
            }

            // 2단계: 찰나의 피크 유지 (Hold - 어둠 속 실루엣이 선명하게 찍히는 순간)
            ApplyFlashState(targetPeakLight, targetPeakExposure, targetPeakBloom, targetPeakChromatic, targetPeakGrain);
            yield return new WaitForSeconds(flashHoldTime);

            // 3단계: 광량 급감 + 눈부심 잔상 & 어둠 회복 (Recovery)
            elapsed = 0f;
            while (elapsed < flashRecoveryTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / flashRecoveryTime);

                // 실제 조명은 초반 30% 구간에서 빠르게 꺼짐
                float lightT = Mathf.Clamp01(t / 0.3f);
                float currentLight = Mathf.Lerp(targetPeakLight, 0f, lightT * lightT);

                // 노출(Exposure): 전반부(0~35%)는 과노출 -> 살짝 어두움(암순응), 후반부(35~100%)는 원래 밝기로 서서히 복구
                float currentExposure;
                if (t < 0.35f)
                {
                    float dipT = t / 0.35f;
                    currentExposure = Mathf.Lerp(targetPeakExposure, targetBlindDip, dipT);
                }
                else
                {
                    float recT = (t - 0.35f) / 0.65f;
                    currentExposure = Mathf.Lerp(targetBlindDip, _baseExposure, recT);
                }

                // 블룸, 색수차, 노이즈는 부드럽게 원상 복구 (Ease-Out)
                float easeOut = 1f - Mathf.Pow(1f - t, 2f);
                float currentBloom = Mathf.Lerp(targetPeakBloom, _baseBloom, easeOut);
                float currentChromatic = Mathf.Lerp(targetPeakChromatic, _baseChromatic, easeOut);
                float currentGrain = Mathf.Lerp(targetPeakGrain, _baseGrain, easeOut);

                ApplyFlashState(currentLight, currentExposure, currentBloom, currentChromatic, currentGrain);
                yield return null;
            }

            ResetVFXToBase();
            _flashCoroutine = null;
        }

        private void ApplyFlashState(float lightVal, float exposureVal, float bloomVal, float chromaticVal, float grainVal)
        {
            if (flashLight != null)
            {
                flashLight.intensity = lightVal;
                if (lightVal <= 0.01f) flashLight.enabled = false;
            }

            if (_colorAdjustments != null) _colorAdjustments.postExposure.value = exposureVal;
            if (_bloom != null) _bloom.intensity.value = bloomVal;
            if (_chromaticAberration != null) _chromaticAberration.intensity.value = chromaticVal;
            if (_filmGrain != null) _filmGrain.intensity.value = grainVal;
        }

        private void ResetVFXToBase()
        {
            ApplyFlashState(0f, _baseExposure, _baseBloom, _baseChromatic, _baseGrain);
        }

        /// <summary>
        /// 추후 설정(Settings) 메뉴에서 광과민성 완화 옵션을 바꿀 때 호출
        /// </summary>
        public void SetFlashIntensityMultiplier(float multiplier)
        {
            flashIntensityMultiplier = Mathf.Clamp(multiplier, 0.25f, 1.0f);
        }
    }
}