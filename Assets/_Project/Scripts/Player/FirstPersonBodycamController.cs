using UnityEngine;
using UnityEngine.InputSystem;
using RecVerify.Audio;

namespace RecVerify.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonBodycamController : MonoBehaviour
    {
        [Header("필수 연결 오브젝트")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Light bodycamLight;

        [Header("이동 속도 설정")]
        [SerializeField] private float walkSpeed = 3.0f;
        [SerializeField] private float sprintSpeed = 4.8f;
        [SerializeField] private float crouchSpeed = 1.7f;
        [SerializeField] private float gravity = -19.62f;

        [Header("앉기(Crouch) 설정")]
        [SerializeField] private float standHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.1f;
        [SerializeField] private float standEyeHeight = 1.65f;
        [SerializeField] private float crouchEyeHeight = 0.95f;
        [SerializeField] private float crouchTransitionSpeed = 10f;

        [Header("바디캠 시점 회전 설정")]
        [SerializeField] private float mouseSensitivity = 0.15f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;
        [Tooltip("값이 낮을수록 바디캠 특유의 묵직한 회전 지연이 강해집니다.")]
        [SerializeField] private float lookSmoothSpeed = 18f;

        [Header("바디캠 걸음 흔들림(Head-Bob) 설정")]
        [SerializeField] private float walkBobFrequency = 8f;
        [SerializeField] private float walkBobAmplitude = 0.035f;
        [SerializeField] private float sprintBobFrequency = 13f;
        [SerializeField] private float sprintBobAmplitude = 0.065f;
        [SerializeField] private float bobReturnSpeed = 8f;

        private CharacterController _controller;
        private GameInputActions _input;

        private float _targetYaw;
        private float _targetPitch;
        private float _currentYaw;
        private float _currentPitch;

        private float _verticalVelocity;
        private float _currentEyeHeight;
        private float _bobTimer;
        private Vector3 _currentBobOffset;
        private bool _isCrouching;

        private float _prevBobSin;
        private bool _headBobEnabled = true;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = new GameInputActions();

            // 씬에 배치해 둔 플레이어의 초기 정면 방향을 유지
            _targetYaw = _currentYaw = transform.eulerAngles.y;
            _currentEyeHeight = standEyeHeight;
        }

        private void OnEnable()
        {
            _input.Player.Enable();
            _input.Player.ToggleLight.performed += OnToggleLight;
        }

        private void OnDisable()
        {
            _input.Player.ToggleLight.performed -= OnToggleLight;
            _input.Player.Disable();
        }

        private void OnDestroy()
        {
            _input.Dispose();
        }

        private void Start()
        {
            // 실행 시 마우스 커서를 화면 중앙에 고정하고 숨김
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            HandleLook();
            HandleCrouch();
            HandleMovement();
            HandleHeadBob();
        }

        private void HandleLook()
        {
            Vector2 lookInput = _input.Player.Look.ReadValue<Vector2>();

            // Mouse Delta는 이미 프레임 간 이동량이므로 Time.deltaTime을 곱하지 않음
            _targetYaw += lookInput.x * mouseSensitivity;
            _targetPitch -= lookInput.y * mouseSensitivity;
            _targetPitch = Mathf.Clamp(_targetPitch, minPitch, maxPitch);

            // 프레임 속도에 상관없이 일정한 바디캠 회전 관성을 주는 지수 감쇠 보간
            float smoothFactor = 1f - Mathf.Exp(-lookSmoothSpeed * Time.deltaTime);
            _currentYaw = Mathf.Lerp(_currentYaw, _targetYaw, smoothFactor);
            _currentPitch = Mathf.Lerp(_currentPitch, _targetPitch, smoothFactor);

            // 좌우(Yaw)는 플레이어 몸통, 상하(Pitch)는 카메라 피벗만 회전
            transform.rotation = Quaternion.Euler(0f, _currentYaw, 0f);
            cameraPivot.localRotation = Quaternion.Euler(_currentPitch, 0f, 0f);
        }

        private void HandleCrouch()
        {
            bool wantsToCrouch = _input.Player.Crouch.IsPressed();

            if (wantsToCrouch)
            {
                _isCrouching = true;
            }
            else if (_isCrouching && CanStandUp())
            {
                _isCrouching = false;
            }

            float targetHeight = _isCrouching ? crouchHeight : standHeight;
            float targetEye = _isCrouching ? crouchEyeHeight : standEyeHeight;

            float t = 1f - Mathf.Exp(-crouchTransitionSpeed * Time.deltaTime);
            _controller.height = Mathf.Lerp(_controller.height, targetHeight, t);
            _controller.center = new Vector3(0f, _controller.height * 0.5f, 0f);
            _currentEyeHeight = Mathf.Lerp(_currentEyeHeight, targetEye, t);
        }

        private bool CanStandUp()
        {
            // 앉은 상태에서 일어날 머리 위 공간에 장애물이 있는지 검사
            float radius = _controller.radius * 0.9f;
            Vector3 bottom = transform.position + Vector3.up * (crouchHeight + radius * 0.5f);
            Vector3 top = transform.position + Vector3.up * (standHeight - radius);

            Collider[] hits = Physics.OverlapCapsule(bottom, top, radius);
            foreach (Collider hit in hits)
            {
                if (!hit.isTrigger && !hit.transform.IsChildOf(transform))
                {
                    return false;
                }
            }
            return true;
        }

        private void HandleMovement()
        {
            Vector2 moveInput = _input.Player.Move.ReadValue<Vector2>();
            bool isSprinting = _input.Player.Sprint.IsPressed() && !_isCrouching && moveInput.y > 0.1f;

            float currentSpeed = _isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : walkSpeed);

            Vector3 moveDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            if (moveDir.sqrMagnitude > 1f)
            {
                moveDir.Normalize(); // 대각선 이동 시 속도가 1.414배 빨라지는 현상 방지
            }

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f; // 바닥에 안정적으로 밀착
            }

            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 finalVelocity = moveDir * currentSpeed + Vector3.up * _verticalVelocity;
            _controller.Move(finalVelocity * Time.deltaTime);
        }

        private void HandleHeadBob()
        {
            Vector2 moveInput = _input.Player.Move.ReadValue<Vector2>();
            bool isMoving = moveInput.sqrMagnitude > 0.01f && _controller.isGrounded;

            if (isMoving)
            {
                bool isSprinting = _input.Player.Sprint.IsPressed() && !_isCrouching && moveInput.y > 0.1f;
                float freq = isSprinting ? sprintBobFrequency : walkBobFrequency;
                float amp = isSprinting ? sprintBobAmplitude : walkBobAmplitude;
                if (!_headBobEnabled) amp = 0f;

                _bobTimer += Time.deltaTime * freq;
                float curSin = Mathf.Sin(_bobTimer);

                // 시점이 위에서 아래로 떨어질 때마다 발소리 1회 재생
                if (_prevBobSin >= 0f && curSin < 0f)
                {
                    HorrorAudioManager.Instance?.PlayFootstep(isSprinting, _isCrouching);
                }
                _prevBobSin = curSin;

                float bobY = curSin * amp;
                float bobX = Mathf.Cos(_bobTimer * 0.5f) * (amp * 0.6f);

                Vector3 targetOffset = new Vector3(bobX, bobY, 0f);
                _currentBobOffset = Vector3.Lerp(_currentBobOffset, targetOffset, Time.deltaTime * bobReturnSpeed);
            }
            else
            {
                _bobTimer = 0f;
                _prevBobSin = 0f;
                _currentBobOffset = Vector3.Lerp(_currentBobOffset, Vector3.zero, Time.deltaTime * bobReturnSpeed);
            }

            cameraPivot.localPosition = new Vector3(
                _currentBobOffset.x,
                _currentEyeHeight + _currentBobOffset.y,
                0f
            );
        }

        private void OnToggleLight(InputAction.CallbackContext context)
        {
            if (bodycamLight != null)
            {
                bodycamLight.enabled = !bodycamLight.enabled;
                HorrorAudioManager.Instance?.PlayFlashlightToggle(bodycamLight.enabled);
            }
        }
        public void SetMouseSensitivity(float sensitivity)
        {
            mouseSensitivity = Mathf.Clamp(sensitivity, 0.03f, 0.5f);
        }

        public void SetHeadBobEnabled(bool enabled)
        {
            _headBobEnabled = enabled;
        }
    }
}