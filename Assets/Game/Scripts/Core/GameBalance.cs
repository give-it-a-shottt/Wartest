using System;
using UnityEngine;

namespace WayHome
{
    public enum EnemyKind { Rifleman, Assault, Sniper, Leader }
    public enum Difficulty { Story, Normal, Realistic }

    [Serializable]
    public class WeaponSpec
    {
        public string displayName = "구형 소총";
        public float bodyDamage = 34f;
        public float headMultiplier = 3f;
        public float roundsPerMinute = 600f;
        public int magazineSize = 30;
        public float reloadSeconds = 2.6f;
        [Tooltip("탄창 확인에 걸리는 시간(초)")] public float checkSeconds = 1.4f;
        [Tooltip("한 발마다 위로 튀는 각도")] public float recoilPitch = 0.95f;
        [Tooltip("한 발마다 좌우로 튀는 최대 각도")] public float recoilYaw = 0.38f;
        [Tooltip("조준하지 않을 때 탄이 퍼지는 각도")] public float hipSpread = 2.2f;
        [Tooltip("조준할 때 탄이 퍼지는 각도")] public float aimSpread = 0.12f;
        public float range = 200f;
    }

    [Serializable]
    public class EnemySpec
    {
        public EnemyKind kind;
        public string displayName;
        public float health = 100f;
        public float damage = 12f;
        [Tooltip("노출됐을 때의 초당 평균 발사 수")] public float shotsPerSecond = 2f;
        [Range(0, 1)] public float accuracy = 0.25f;
        public int burst = 3;
    }

    /// <summary>Docs/밸런스시트.xlsx의 값. 숫자를 바꿀 때는 엑셀을 먼저 고치고 여기를 맞춘다.</summary>
    [CreateAssetMenu(menuName = "The Way Home/Game Balance")]
    public class GameBalance : ScriptableObject
    {
        [Header("플레이어")]
        public float playerHealth = 100f;
        public float regenCap = 30f;
        public float regenPerSecond = 5f;
        public float regenDelay = 5f;
        public float bandageHeal = 40f;
        public float bandageSeconds = 4f;
        public int startBandages = 2;

        [Header("무기")]
        public WeaponSpec oldRifle = new WeaponSpec();
        public int maxCarriedRounds = 150;
        [Tooltip("탄약 상자가 채워 주는 최소 보유량")] public int minimumRounds = 30;
        [Tooltip("쓰러진 적이 남기는 탄약")] public int roundsPerEnemy = 5;

        [Header("적")]
        public EnemySpec[] enemies =
        {
            new EnemySpec { kind = EnemyKind.Rifleman, displayName = "소총수", health = 100, damage = 12, shotsPerSecond = 2f, accuracy = .25f, burst = 3 },
            new EnemySpec { kind = EnemyKind.Assault, displayName = "돌격병", health = 80, damage = 9, shotsPerSecond = 4f, accuracy = .35f, burst = 5 },
            new EnemySpec { kind = EnemyKind.Sniper, displayName = "저격수", health = 80, damage = 60, shotsPerSecond = .2f, accuracy = .6f, burst = 1 },
            new EnemySpec { kind = EnemyKind.Leader, displayName = "분대장", health = 120, damage = 12, shotsPerSecond = 2.5f, accuracy = .3f, burst = 3 },
        };
        [Tooltip("발견한 뒤 첫 발까지의 시간(초)")] public float reactionSeconds = 0.6f;
        [Tooltip("동시에 쏠 수 있는 적의 수")] public int maxSimultaneousShooters = 3;

        [Header("휴대폰 배터리 (1 = 100%)")]
        [Range(0, 1)] public float startBattery = 0.60f;
        public float idleDrainPerMinute = 0.001f;
        public float screenDrainPerMinute = 0.01f;
        public float lightDrainPerMinute = 0.02f;

        [Header("난이도 (이야기, 보통, 현실)")]
        public Difficulty difficulty = Difficulty.Normal;
        public float[] damageScale = { 0.7f, 1f, 1.5f };
        public float[] ammoScale = { 1.3f, 1f, 0.85f };

        public float DamageScale => damageScale[(int)difficulty];
        public int EnemyDrop => Mathf.RoundToInt(roundsPerEnemy * ammoScale[(int)difficulty]);

        public EnemySpec Get(EnemyKind kind)
        {
            foreach (var e in enemies) if (e.kind == kind) return e;
            throw new ArgumentException($"밸런스 값이 없는 적: {kind}");
        }
    }
}
