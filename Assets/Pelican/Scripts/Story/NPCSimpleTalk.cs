using UnityEngine;

namespace Pelican
{
    /// 퀘스트 없이 말만 거는 NPC: [E] 로 말 걸면 아래 대사를 말함 (머리 위 말풍선. 말풍선 모양·시간은 DialogUI 에서 정함)
    [RequireComponent(typeof(QuestNPC))]
    public class NPCSimpleTalk : MonoBehaviour
    {
        [Tooltip("말 걸면 하는 대사 (여러 줄이면 차례로 넘어감)")] [TextArea] public string[] lines = { "인생은 한방이라네, 친구" };

        void Start()
        {
            var q = GetComponent<QuestNPC>();
            q.talk = () => { if (DialogUI.I != null && lines != null && lines.Length > 0) DialogUI.I.Say(q.npcName, lines); };
        }
    }
}
