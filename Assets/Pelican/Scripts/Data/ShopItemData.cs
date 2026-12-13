using UnityEngine;

namespace Pelican
{
    [CreateAssetMenu(menuName = "Pelican/Shop Item", fileName = "ShopItem")]
    public class ShopItemData : ScriptableObject
    {
        public string displayName;
        [Tooltip("상점에서 이름 아래 나오는 설명 한 줄 (영어)")] public string description;
        public ItemKind kind;
        [Tooltip("섬 1단계 기준 가격 (희귀 물고기 몇 마리 값)")] public float priceRareUnits = 10f;
        [Tooltip("0보다 크면 위 값 대신 이 가격(원) 그대로")] public int fixedPrice;
        [Tooltip("(예전 상인 배용) 배 한 번 방문당 구매 제한")] public int limitPerVisit = 1;
        [Tooltip("(예전 상인 배용) 항상 진열")] public bool alwaysListed;
        [Range(0, 1)] public float listChance = 1f;

        [Header("배 (kind = Boat 일 때)")]
        [Tooltip("배 속도 (m/s)")] public float boatSpeed = 15f;
        [Tooltip("임시 모델 모양: 0 나무배, 1 보트, 2 요트 (prefab 을 넣으면 그 모델을 씀)")] public int boatStyle;
        [Tooltip("몇 인승 (멀티 최대 4명)")] [Range(1, 4)] public int seats = 1;
        [Tooltip("앉는 자리들 (배 기준, 물 높이 = y 0). 0번 = 운전석")] public Vector3[] seatPositions;
        [Tooltip("배 바닥이 물에 잠기는 깊이 (m)")] public float draft = 0.15f;
        [Tooltip("모델 크기 배율 (x 폭, y 높이, z 길이)")] public Vector3 modelScale = Vector3.one;

        [Header("탄약 (kind = Ammo 일 때)")]
        [Tooltip("이 탄약을 쓰는 총 (한 상자 = 그 총 탄창 하나만큼의 총알)")] public ItemKind ammoFor = ItemKind.Pistol;

        [Header("교체용 에셋 (비워두면 임시 모델)")]
        public GameObject prefab;
        public Sprite icon;
    }
}
