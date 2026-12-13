using UnityEngine;

namespace Pelican
{
    /// 생물 1종의 데이터. prefab/icon 을 넣으면 임시 모델 대신 사용됩니다.
    [CreateAssetMenu(menuName = "Pelican/Creature Data", fileName = "Creature")]
    public class CreatureData : ScriptableObject
    {
        public string displayName;
        public Grade grade;
        public Habitat habitat;
        [Tooltip("리깅 공유 그룹")] public RigGroup rig;
        public SizeClass sizeClass = SizeClass.M;
        [Tooltip("임시 모델 길이(m), 크기 배율 1 기준")] public float visualLength = 0.5f;

        [Header("공격형")]
        public bool aggressive;
        [Tooltip("1배 크기 펠리컨이 몇 번 물리면 죽는지")] public int hitsToKillAt1x;

        [Header("특수 행동")]
        [Tooltip("수달: 바닥/상자/수면의 아이템을 훔쳐감")] public bool isThief;
        [Tooltip("물 생물이지만 육지에도 올라와서 돌아다님 (수달 등)")] public bool amphibious;
        [Tooltip("이동 속도 배율 (1 = 기본)")] public float speedMult = 1f;
        [Tooltip("상어처럼 수면 바로 아래로 다녀서 등지느러미가 물 위로 보임")] public bool showFin;
        [Tooltip("물 위로 뛰어오름 (끄면 그냥 점프·공격 점프 모두 안 함: 오징어·개복치 등)")] public bool canLeap = true;
        [Tooltip("무리 지어 다니는 마리 수 (최소~최대). 1~1 이면 혼자 다님 (피라냐 등). 바다에서 저절로 생길 때만")] public Vector2Int school = new Vector2Int(1, 1);

        [Header("교체용 에셋 (비워두면 임시 모델)")]
        public GameObject prefab;
        public Sprite icon;
    }
}
