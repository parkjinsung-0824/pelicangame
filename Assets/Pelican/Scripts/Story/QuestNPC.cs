using UnityEngine;

namespace Pelican
{
    /// E 로 말 거는 NPC. 말 걸 때 할 일은 StoryManager 가 정해줌
    [SelectionBase] // 씬에서 NPC 몸을 클릭하면 이 맨 위 오브젝트가 선택됨 (몸 메시만 옮겨지는 실수 방지)
    public class QuestNPC : Interactable
    {
        public string npcName = "NPC";
        [System.NonSerialized] public System.Action talk;
        [System.NonSerialized] public System.Func<bool> canTalk;
        [Tooltip("대화 카메라 자리 (비우면 자동으로 얼굴 클로즈업)")] public Transform talkCamera;

        public override string Prompt
        {
            get
            {
                if (talk == null) return "";
                if (canTalk != null && !canTalk()) return "";
                if (DialogUI.I != null && DialogUI.I.IsOpen) return "";
                return "[E] Talk";
            }
        }

        public override void Interact(PelicanInteractor who)
        {
            if (talk == null || (canTalk != null && !canTalk())) return;
            var cr = GetComponent<Creature>(); if (cr != null && cr.brain != null) cr.brain.talked = true; // 말을 걸었으니 이제부터 때릴 수 있음
            if (DialogUI.I != null) DialogUI.I.focus = transform; // 말 거는 동안 카메라가 이 NPC 얼굴을 확대
            talk();
            if (DialogUI.I != null && !DialogUI.I.IsOpen) DialogUI.I.focus = null;
        }
    }
}
