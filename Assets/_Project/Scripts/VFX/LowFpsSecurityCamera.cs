using System.Collections;
using UnityEngine;

namespace RecVerify.VFX
{
    [RequireComponent(typeof(Camera))]
    public class LowFpsSecurityCamera : MonoBehaviour
    {
        [Header("CCTV 프레임 제한 설정")]
        [Range(1f, 30f)]
        [SerializeField] private float targetFps = 12f;

        private Camera _camera;
        private Coroutine _renderCoroutine;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            // 자동 매 프레임 렌더링을 끄고, 코루틴에서 초당 12회만 수동 렌더링해 성능 절약 + CCTV 느낌 구현
            _camera.enabled = false;
        }

        private void OnEnable()
        {
            _renderCoroutine = StartCoroutine(RenderLoopRoutine());
        }

        private void OnDisable()
        {
            if (_renderCoroutine != null)
            {
                StopCoroutine(_renderCoroutine);
                _renderCoroutine = null;
            }
        }

        private IEnumerator RenderLoopRoutine()
        {
            WaitForEndOfFrame waitEndOfFrame = new WaitForEndOfFrame();

            while (true)
            {
                yield return waitEndOfFrame;

                if (_camera != null && _camera.targetTexture != null)
                {
                    _camera.Render();
                }

                yield return new WaitForSeconds(1f / Mathf.Max(1f, targetFps));
            }
        }
    }
}