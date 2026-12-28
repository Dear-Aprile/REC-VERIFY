using System.Collections;
using UnityEngine;
using RecVerify.VFX;

namespace RecVerify.Anomaly
{
    [RequireComponent(typeof(AnomalyTarget))]
    public class FlashRevealedAnomaly : MonoBehaviour
    {
        [Header("은신 해제(노출) 설정")]
        [Tooltip("플래시를 맞은 뒤 모습과 촬영 판정이 유지되는 시간(초) — 3초 녹화보다 넉넉하게 5초 권장")]
        [SerializeField] private float revealDuration = 5.0f;
        [Tooltip("사라지기 직전 경고 깜빡임이 시작되는 남은 시간(초)")]
        [SerializeField] private float flickerWarningDuration = 1.2f;
        [SerializeField] private float flickerInterval = 0.08f;

        private AnomalyTarget _anomalyTarget;
        private Renderer[] _renderers;
        private Coroutine _revealCoroutine;

        private void Awake()
        {
            _anomalyTarget = GetComponent<AnomalyTarget>();
            _renderers = GetComponentsInChildren<Renderer>(true);
        }

        private void OnEnable()
        {
            BodycamFlashController.OnFlashFired += HandleFlashFired;
            SetHiddenState();
        }

        private void OnDisable()
        {
            BodycamFlashController.OnFlashFired -= HandleFlashFired;
            if (_revealCoroutine != null)
            {
                StopCoroutine(_revealCoroutine);
                _revealCoroutine = null;
            }
        }

        private void HandleFlashFired(Vector3 flashOrigin, Vector3 flashForward, float flashRange, float spotAngle)
        {
            Vector3 targetPos = _anomalyTarget.TargetPosition;
            Vector3 toTarget = targetPos - flashOrigin;
            float distance = toTarget.magnitude;

            // 1. 사거리 밖이면 무시
            if (distance > flashRange) return;

            // 2. 플래시 조사 각도 밖이면 무시 (약간 여유 배율 0.55 적용)
            Vector3 dir = toTarget / Mathf.Max(0.0001f, distance);
            if (Vector3.Angle(flashForward, dir) > spotAngle * 0.55f) return;

            // 3. 벽이나 닫힌 철문 뒤에 가려져 있으면 무시
            if (Physics.Raycast(flashOrigin, dir, out RaycastHit hit, distance + 0.1f))
            {
                bool hitSelf = hit.transform == transform || hit.transform.IsChildOf(transform);
                if (!hitSelf) return;
            }

            // 플래시 직격 성공 -> 모습 드러냄!
            if (_revealCoroutine != null)
            {
                StopCoroutine(_revealCoroutine);
            }
            _revealCoroutine = StartCoroutine(RevealSequenceRoutine());
        }

        private IEnumerator RevealSequenceRoutine()
        {
            SetVisible(true);
            _anomalyTarget.IsDetectable = true;

            float solidTime = Mathf.Max(0f, revealDuration - flickerWarningDuration);
            yield return new WaitForSeconds(solidTime);

            // 사라지기 직전 1.2초 동안 치지직 깜빡임 경고 (이 동안에도 녹화는 가능!)
            float elapsed = 0f;
            bool visible = true;
            while (elapsed < flickerWarningDuration)
            {
                visible = !visible;
                SetVisible(visible);
                yield return new WaitForSeconds(flickerInterval);
                elapsed += flickerInterval;
            }

            SetHiddenState();
            _revealCoroutine = null;
        }

        private void SetHiddenState()
        {
            SetVisible(false);
            if (_anomalyTarget != null)
            {
                _anomalyTarget.IsDetectable = false;
            }
        }

        private void SetVisible(bool visible)
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].enabled = visible;
                }
            }
        }
    }
}