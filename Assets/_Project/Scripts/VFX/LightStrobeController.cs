using System.Collections;
using UnityEngine;

namespace RecVerify.VFX
{
    [RequireComponent(typeof(Light))]
    public class LightStrobeController : MonoBehaviour
    {
        [Header("점멸(Strobe) 설정")]
        [SerializeField] private float minFlickerInterval = 0.04f;
        [SerializeField] private float maxFlickerInterval = 0.14f;
        [SerializeField] private float strobePeakMultiplier = 1.8f;

        private Light _light;
        private float _baseIntensity;
        private Coroutine _strobeCoroutine;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
        }

        /// <summary>
        /// 지정한 시간(초) 동안 형광등을 강하게 점멸시킨 뒤 원래 밝기로 복구
        /// </summary>
        public void TriggerStrobe(float duration = 2.8f)
        {
            if (_strobeCoroutine != null)
            {
                StopCoroutine(_strobeCoroutine);
            }
            _strobeCoroutine = StartCoroutine(StrobeRoutine(duration));
        }

        private IEnumerator StrobeRoutine(float duration)
        {
            float elapsed = 0f;
            bool isOn = false;

            while (elapsed < duration)
            {
                isOn = !isOn;
                _light.enabled = true;
                _light.intensity = isOn
                    ? _baseIntensity * Random.Range(0.9f, strobePeakMultiplier)
                    : 0f;

                float wait = Random.Range(minFlickerInterval, maxFlickerInterval);
                elapsed += wait;
                yield return new WaitForSeconds(wait);
            }

            // 원래 상태로 깔끔하게 복구
            _light.enabled = true;
            _light.intensity = _baseIntensity;
            _strobeCoroutine = null;
        }
    }
}