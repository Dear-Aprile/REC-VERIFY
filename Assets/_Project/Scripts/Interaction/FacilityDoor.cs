using UnityEngine;
using RecVerify.Audio;

namespace RecVerify.Interaction
{
    public class FacilityDoor : MonoBehaviour, IInteractable
    {
        [Header("철문 설정")]
        [SerializeField] private string doorName = "DOOR";
        [Tooltip("-95: 반시계(복도/구역A 안쪽) / +95: 시계(구역B 안쪽)")]
        [SerializeField] private float openAngle = -95f;
        [SerializeField] private float openSpeed = 6f;
        [SerializeField] private bool isLocked = false;

        private bool _isOpen;
        private Quaternion _closedRotation;
        private Quaternion _openRotation;

        public string PromptText
        {
            get
            {
                if (isLocked) return $"[LOCKED] {doorName}";
                return _isOpen ? $"[E] CLOSE {doorName}" : $"[E] OPEN {doorName}";
            }
        }

        public bool CanInteract => true;

        private void Awake()
        {
            _closedRotation = transform.localRotation;
            _openRotation = _closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        }

        private void Update()
        {
            Quaternion targetRot = _isOpen ? _openRotation : _closedRotation;
            float t = 1f - Mathf.Exp(-openSpeed * Time.deltaTime);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, t);
        }
        public string DoorName => doorName;

        public void SetLocked(bool locked)
        {
            isLocked = locked;
            if (locked) _isOpen = false;
        }

        public void Interact()
        {
            if (isLocked)
            {
                HorrorAudioManager.Instance?.PlayDoorLocked();
                Debug.Log($"[FacilityDoor] {doorName} is locked.");
                return;
            }

            _isOpen = !_isOpen;
            HorrorAudioManager.Instance?.PlayDoorToggle(_isOpen);
        }

        public void CloseDoor()
        {
            _isOpen = false;
        }

        /// <summary>
        /// 추후 Shift 진행 중 이벤트로 문을 잠그거나 열 때 호출
        /// </summary>

    }
}