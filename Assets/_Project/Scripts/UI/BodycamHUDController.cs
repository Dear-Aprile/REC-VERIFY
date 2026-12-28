using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RecVerify.VFX;

namespace RecVerify.UI
{
    public class BodycamHUDController : MonoBehaviour
    {
        [Header("연동 컨트롤러 (Player 오브젝트 연결)")]
        [SerializeField] private BodycamFlashController flashController;
        [SerializeField] private BodycamGlitchController glitchController;

        [Header("좌측 상단 REC UI")]
        [SerializeField] private Image recDotImage;
        [SerializeField] private float recBlinkInterval = 0.6f;

        [Header("우측 상단 타임코드 UI")]
        [SerializeField] private TextMeshProUGUI timecodeText;
        [SerializeField] private string datePrefix = "2026-12-28";
        [SerializeField] private int startHour = 2;
        [SerializeField] private int startMinute = 14;
        [Tooltip("글리치 수치가 이 값을 넘으면 타임코드가 깨짐")]
        [SerializeField] private float timecodeGlitchThreshold = 0.18f;

        [Header("우측 상단 플래시 게이지 UI")]
        [SerializeField] private RectTransform flashBarFill;
        [SerializeField] private Image flashBarFillImage;
        [SerializeField] private TextMeshProUGUI flashLabelText;
        [SerializeField] private Color readyColor = new Color(0.86f, 0.91f, 1f, 1f);
        [SerializeField] private Color chargingColor = new Color(1f, 0.55f, 0.25f, 0.85f);

        [Header("하단 오디오 파형 UI")]
        [SerializeField] private Transform waveformContainer;
        [SerializeField] private float minBarHeight = 6f;
        [SerializeField] private float idleMaxBarHeight = 18f;
        [SerializeField] private float glitchMaxBarHeight = 56f;
        [SerializeField] private float waveSpeed = 6f;

        private DateTime _shiftStartTime;
        private float _blinkTimer;
        private bool _isDotVisible = true;
        private RectTransform[] _waveBars;

        private void Awake()
        {
            _shiftStartTime = new DateTime(2026, 12, 28, startHour, startMinute, 0);
            CacheWaveformBars();
        }

        private void CacheWaveformBars()
        {
            if (waveformContainer == null) return;

            // 막대 8개를 일일이 드래그하지 않고 부모 컨테이너에서 자동으로 수집
            int count = waveformContainer.childCount;
            _waveBars = new RectTransform[count];
            for (int i = 0; i < count; i++)
            {
                _waveBars[i] = waveformContainer.GetChild(i) as RectTransform;
            }
        }

        private void Update()
        {
            UpdateRecBlink();
            UpdateTimecode();
            UpdateFlashGauge();
            UpdateAudioWaveform();
        }

        private void UpdateRecBlink()
        {
            if (recDotImage == null) return;

            _blinkTimer += Time.deltaTime;
            if (_blinkTimer >= recBlinkInterval)
            {
                _blinkTimer = 0f;
                _isDotVisible = !_isDotVisible;
                recDotImage.enabled = _isDotVisible;
            }
        }

        private void UpdateTimecode()
        {
            if (timecodeText == null) return;

            float glitchLevel = glitchController != null ? glitchController.CurrentGlitchLevel : 0f;

            // 글리치가 심해지면 타임코드 숫자가 무작위로 깨지는 공포 연출
            if (glitchLevel >= timecodeGlitchThreshold)
            {
                int r1 = UnityEngine.Random.Range(10, 99);
                int r2 = UnityEngine.Random.Range(10, 99);
                int r3 = UnityEngine.Random.Range(10, 99);
                timecodeText.text = $"{datePrefix} {r1}:{r2}:{r3}";
                timecodeText.color = new Color(1f, 0.35f, 0.35f, 1f);
                return;
            }

            DateTime current = _shiftStartTime.AddSeconds(Time.time);
            timecodeText.text = $"{datePrefix} {current:HH:mm:ss}";
            timecodeText.color = Color.white;
        }

        private void UpdateFlashGauge()
        {
            if (flashController == null) return;

            float progress = flashController.CooldownProgress;
            bool isReady = flashController.IsReady;

            if (flashBarFill != null)
            {
                flashBarFill.localScale = new Vector3(progress, 1f, 1f);
            }

            if (flashBarFillImage != null)
            {
                flashBarFillImage.color = isReady ? readyColor : chargingColor;
            }

            if (flashLabelText != null)
            {
                flashLabelText.text = isReady ? "FLASH READY" : "RECHARGING...";
                flashLabelText.color = isReady ? readyColor : chargingColor;
            }
        }

        private void UpdateAudioWaveform()
        {
            if (_waveBars == null || _waveBars.Length == 0) return;

            float glitch = glitchController != null ? glitchController.CurrentGlitchLevel : 0f;
            float noise = glitchController != null ? glitchController.CurrentNoiseLevel : 0f;

            // 평상시엔 잔잔하게 출렁이다가, 글리치/노이즈가 커지면 격렬하게 튐
            float disturbance = Mathf.Clamp01(glitch * 1.4f + Mathf.Max(0f, noise - 0.05f) * 2.0f);
            float currentMaxHeight = Mathf.Lerp(idleMaxBarHeight, glitchMaxBarHeight, disturbance);
            float speed = Mathf.Lerp(waveSpeed, waveSpeed * 3.5f, disturbance);

            for (int i = 0; i < _waveBars.Length; i++)
            {
                if (_waveBars[i] == null) continue;

                // PerlinNoise를 사용해 막대마다 부드럽고 유기적으로 출렁이는 파형 생성
                float sample = Mathf.PerlinNoise(Time.time * speed, i * 1.7f);
                float targetHeight = Mathf.Lerp(minBarHeight, currentMaxHeight, sample);

                Vector2 size = _waveBars[i].sizeDelta;
                size.y = targetHeight;
                _waveBars[i].sizeDelta = size;
            }
        }
    }
}