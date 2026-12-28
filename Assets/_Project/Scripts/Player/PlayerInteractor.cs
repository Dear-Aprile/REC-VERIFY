using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using RecVerify.Interaction;

namespace RecVerify.Player
{
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("감지 설정")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactDistance = 2.8f;
        [SerializeField] private LayerMask interactableLayer;

        [Header("HUD UI 연결")]
        [SerializeField] private TextMeshProUGUI promptTextUI;
        [SerializeField] private Image crosshairDot;
        [SerializeField] private Color normalCrosshairColor = new Color(1f, 1f, 1f, 0.5f);
        [SerializeField] private Color highlightCrosshairColor = new Color(0.55f, 0.85f, 1f, 1f);
        [SerializeField] private float highlightScale = 1.8f;

        private GameInputActions _input;
        private IInteractable _currentTarget;

        private void Awake()
        {
            _input = new GameInputActions();
            ClearTarget(force: true);
        }

        private void OnEnable()
        {
            _input.Player.Enable();
            _input.Player.Interact.performed += OnInteractPerformed;
        }

        private void OnDisable()
        {
            _input.Player.Interact.performed -= OnInteractPerformed;
            _input.Player.Disable();
        }

        private void OnDestroy()
        {
            _input.Dispose();
        }

        private void Update()
        {
            CheckForInteractable();
        }

        private void CheckForInteractable()
        {
            if (playerCamera == null) return;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

            // 벽 너머의 문을 투시해 여는 버그를 막기 위해 전체 레이어로 먼저 발사
            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, ~0, QueryTriggerInteraction.Collide))
            {
                bool isInteractableLayer = ((1 << hit.collider.gameObject.layer) & interactableLayer.value) != 0;

                if (isInteractableLayer)
                {
                    // Collider는 자식(DoorMesh), 스크립트는 부모(DoorPivot)에 있으므로 GetComponentInParent 사용
                    IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
                    if (interactable != null && interactable.CanInteract)
                    {
                        SetTarget(interactable);
                        return;
                    }
                }
            }

            ClearTarget(force: false);
        }

        private void SetTarget(IInteractable target)
        {
            _currentTarget = target;

            if (promptTextUI != null)
            {
                promptTextUI.text = target.PromptText;
                promptTextUI.gameObject.SetActive(true);
            }

            if (crosshairDot != null)
            {
                crosshairDot.color = highlightCrosshairColor;
                crosshairDot.rectTransform.localScale = Vector3.one * highlightScale;
            }
        }

        private void ClearTarget(bool force)
        {
            if (!force && _currentTarget == null) return;

            _currentTarget = null;

            if (promptTextUI != null)
            {
                promptTextUI.gameObject.SetActive(false);
            }

            if (crosshairDot != null)
            {
                crosshairDot.color = normalCrosshairColor;
                crosshairDot.rectTransform.localScale = Vector3.one;
            }
        }

        private void OnInteractPerformed(InputAction.CallbackContext context)
        {
            if (_currentTarget == null || !_currentTarget.CanInteract) return;

            _currentTarget.Interact();

            // 문 여닫은 직후 OPEN <-> CLOSE 문구 즉시 갱신
            if (promptTextUI != null)
            {
                promptTextUI.text = _currentTarget.PromptText;
            }
        }
    }
}