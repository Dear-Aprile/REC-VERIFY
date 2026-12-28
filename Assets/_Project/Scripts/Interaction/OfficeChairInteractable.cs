using UnityEngine;
using RecVerify.Player;

namespace RecVerify.Interaction
{
    public class OfficeChairInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private OfficeViewController officeViewController;
        [SerializeField] private string promptText = "[E] SIT AT DESK";

        public string PromptText => promptText;

        // 자유 이동(FieldRoam) 중일 때만 의자에 [E] 착석 안내 표시
        public bool CanInteract => officeViewController != null && officeViewController.IsInFieldRoam;

        private void Awake()
        {
            if (officeViewController == null)
            {
                officeViewController = FindFirstObjectByType<OfficeViewController>();
            }
        }

        public void Interact()
        {
            if (!CanInteract) return;
            officeViewController.SwitchToView(OfficeViewMode.DeskHub);
        }
    }
}