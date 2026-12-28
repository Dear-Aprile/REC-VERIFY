namespace RecVerify.Interaction
{
    public interface IInteractable
    {
        // 조준했을 때 화면 중앙 아래에 띄울 안내 문구
        string PromptText { get; }

        // 현재 상호작용 가능한 상태인지 여부
        bool CanInteract { get; }

        // E 키를 눌렀을 때 실행될 동작
        void Interact();
    }
}