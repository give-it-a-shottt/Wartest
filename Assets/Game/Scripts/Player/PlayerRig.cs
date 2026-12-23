using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace WayHome
{
    /// <summary>플레이어를 이루는 부품을 묶는다.</summary>
    [DefaultExecutionOrder(-90)]
    public class PlayerRig : MonoBehaviour
    {
        [NoAutoStaticsCleanup] public static PlayerRig Instance { get; private set; }

        public PlayerInputs inputs;
        public PlayerController controller;
        public PlayerVitals vitals;
        public Health health;
        public Weapon weapon;
        public Phone phone;

        /// <summary>이야기가 붙들고 있는 동안(제목 화면)은 움직일 수 없다.</summary>
        public bool Held { get; set; }
        public bool CanAct => !Held && !health.IsDead && GameSession.IsPlaying;
        public Vector3 EyePosition => controller.cam.transform.position;
        public Vector3 ChestPosition => transform.position + Vector3.up * (controller.CurrentHeight * .68f);

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
