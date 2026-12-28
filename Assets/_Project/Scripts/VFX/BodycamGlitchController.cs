using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RecVerify.VFX
{
    public class BodycamGlitchController : MonoBehaviour
    {
        [Header("필수 연결 머티리얼")]
        [SerializeField] private Material glitchMaterial;

        [Header("평상시(기본) 바디캠 수치")]
        [Range(0f, 0.2f)][SerializeField] private float baseGlitch = 0f;
        [Range(0f, 0.3f)][SerializeField] private float baseNoise = 0.04f;
        [Range(0f, 0.3f)][SerializeField] private float baseScanline = 0.08f;

        [Header("이상 현상 최대 근접 시 추가 수치")]
        [SerializeField] private float maxProximityGlitch = 0.45f;
        [SerializeField] private float maxProximityNoise = 0.32f;
        [SerializeField] private float smoothReturnSpeed = 6f;

        [Header("접근성 노이즈 강도 배율 (추후 Settings 연동)")]
        [Range(0f, 1f)][SerializeField] private float noiseStrengthMultiplier = 1.0f;

        [Header("개발용 테스트 키 (G: 글리치 폭발 / H: 근접 노이즈 토글)")]
        [SerializeField] private bool enableDebugKeys = true;

        private static readonly int GlitchId = Shader.PropertyToID("_GlitchIntensity");
        private static readonly int NoiseId = Shader.PropertyToID("_NoiseIntensity");
        private static readonly int ScanlineId = Shader.PropertyToID("_ScanlineIntensity");

        private float _proximityLevel;
        private float _burstGlitchBonus;
        private float _burstNoiseBonus;

        private float _currentGlitch;
        private float _currentNoise;
        private Coroutine _burstCoroutine;

        // HUD(타임코드 글리치, 오디오 파형)에서 현재 노이즈 수치를 읽기 위한 프로퍼티
        public float CurrentGlitchLevel => _currentGlitch;
        public float CurrentNoiseLevel => _currentNoise;

        private void Awake()
        {
            ApplyDefaultValues();
        }

        private void OnDisable()
        {
            // Play 종료 시 원본 머티리얼 수치가 찢어진 채로 남지 않게 원복
            ApplyDefaultValues();
        }

        private void OnApplicationQuit()
        {
            ApplyDefaultValues();
        }

        private void Update()
        {
            HandleDebugInput();

            float targetGlitch = baseGlitch + (_proximityLevel * maxProximityGlitch) + _burstGlitchBonus;
            float targetNoise = baseNoise + (_proximityLevel * maxProximityNoise) + _burstNoiseBonus;

            float t = 1f - Mathf.Exp(-smoothReturnSpeed * Time.deltaTime);
            _currentGlitch = Mathf.Lerp(_currentGlitch, targetGlitch, t);
            _currentNoise = Mathf.Lerp(_currentNoise, targetNoise, t);

            ApplyToMaterial(
                Mathf.Clamp01(_currentGlitch * noiseStrengthMultiplier),
                Mathf.Clamp01(_currentNoise * noiseStrengthMultiplier),
                baseScanline * noiseStrengthMultiplier
            );
        }

        private void HandleDebugInput()
        {
            if (!enableDebugKeys || Keyboard.current == null) return;

            // G 키: 강한 글리치 폭발 테스트
            if (Keyboard.current.gKey.wasPressedThisFrame)
            {
                TriggerGlitchBurst(duration: 0.55f, glitchPeak: 0.9f, noisePeak: 0.55f);
            }

            // H 키: 이상 현상 근접 시 지속 노이즈 토글 테스트
            if (Keyboard.current.hKey.wasPressedThisFrame)
            {
                SetProximityLevel(_proximityLevel > 0.5f ? 0f : 0.85f);
            }
        }

        public void TriggerGlitchBurst(float duration = 0.4f, float glitchPeak = 0.8f, float noisePeak = 0.45f)
        {
            if (_burstCoroutine != null)
            {
                StopCoroutine(_burstCoroutine);
            }
            _burstCoroutine = StartCoroutine(BurstRoutine(duration, glitchPeak, noisePeak));
        }

        public void SetProximityLevel(float level)
        {
            _proximityLevel = Mathf.Clamp01(level);
        }

        public void SetNoiseStrengthMultiplier(float multiplier)
        {
            noiseStrengthMultiplier = Mathf.Clamp01(multiplier);
        }

        private IEnumerator BurstRoutine(float duration, float glitchPeak, float noisePeak)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float decay = 1f - (t * t);

                _burstGlitchBonus = glitchPeak * decay;
                _burstNoiseBonus = noisePeak * decay;
                yield return null;
            }

            _burstGlitchBonus = 0f;
            _burstNoiseBonus = 0f;
            _burstCoroutine = null;
        }

        private void ApplyDefaultValues()
        {
            _proximityLevel = 0f;
            _burstGlitchBonus = 0f;
            _burstNoiseBonus = 0f;
            _currentGlitch = baseGlitch;
            _currentNoise = baseNoise;

            ApplyToMaterial(baseGlitch, baseNoise, baseScanline);
        }

        private void ApplyToMaterial(float glitch, float noise, float scanline)
        {
            if (glitchMaterial == null) return;

            glitchMaterial.SetFloat(GlitchId, glitch);
            glitchMaterial.SetFloat(NoiseId, noise);
            glitchMaterial.SetFloat(ScanlineId, scanline);
        }
    }
}