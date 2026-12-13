using UnityEngine;

namespace Pelican
{
    public enum Grade { Common, Uncommon, Rare, Epic, Legendary, Mythic }
    public enum Habitat { Water, Land, Sky }
    public enum RigGroup { StandardFish, Flat, Eel, Whale, Cephalopod, Crustacean, Quadruped, Turtle, Frog, Bird }
    public enum SizeClass { S, M, L }
    public enum SizeTier { Normal, Purple, Gold, Neon }
    public enum ItemKind { Corpse, Coin, Medkit, Bandage, Canned, Pistol, Shotgun, Sniper, IslandUpgrade, Bait, Steroid, Worm, Map, Boat, Bomb, Treasure, Harpoon, Prince, Mushroom, Rifle, Ammo, Compass, Drone, Soju, Beer, Firewood, Key, GoldKey }

    public static class Names
    {
        public static readonly string[] GradeNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary", "Mythic" };
        public static readonly string[] TierNames = { "", "Purple", "Gold", "Neon Sky" };

        public static Color GradeColor(Grade g)
        {
            switch (g)
            {
                case Grade.Common: return new Color(0.55f, 0.62f, 0.66f);
                case Grade.Uncommon: return new Color(0.23f, 0.65f, 0.36f);
                case Grade.Rare: return new Color(0.24f, 0.49f, 0.69f);
                case Grade.Epic: return new Color(0.56f, 0.36f, 0.85f);
                case Grade.Legendary: return new Color(0.95f, 0.62f, 0.22f);
                default: return new Color(0.9f, 0.28f, 0.3f);
            }
        }

        public static Color TierColor(SizeTier t)
        {
            switch (t)
            {
                case SizeTier.Purple: return new Color(0.61f, 0.36f, 0.9f);
                case SizeTier.Gold: return new Color(1f, 0.72f, 0.01f);
                case SizeTier.Neon: return new Color(0.3f, 0.79f, 0.94f);
                default: return Color.clear;
            }
        }

        public static bool IsGun(ItemKind k) { return k == ItemKind.Pistol || k == ItemKind.Shotgun || k == ItemKind.Sniper || k == ItemKind.Rifle; }

        /// 총마다 한 번 장전하는 탄 수 (탄약 한 상자 = 한 번 장전)
        public static int MagSize(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Pistol: return 12;
                case ItemKind.Rifle: return 30;
                case ItemKind.Shotgun: return 7;
                case ItemKind.Sniper: return 5;
                default: return 0;
            }
        }

        /// 장전하는 데 걸리는 시간 (초)
        public static float ReloadTime(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Pistol: return 1.2f;
                case ItemKind.Rifle: return 1.8f;
                case ItemKind.Shotgun: return 2.2f;
                case ItemKind.Sniper: return 2.5f;
                default: return 1f;
            }
        }
    }
}
