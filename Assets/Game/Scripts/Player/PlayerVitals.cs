using System;
using UnityEngine;

namespace WayHome
{
    /// <summary>체력 회복과 붕대.</summary>
    public class PlayerVitals : MonoBehaviour
    {
        public GameBalance balance;
        public PlayerRig rig;

        public int Bandages { get; private set; }
        public bool IsBandaging { get; private set; }
        public float BandageProgress => IsBandaging ? Mathf.Clamp01((Time.time - started) / balance.bandageSeconds) : 0f;
        public event Action<string> Message;

        float started;

        void Awake()
        {
            rig.health.Init(balance.playerHealth);
            Bandages = balance.startBandages;
        }

        void Update()
        {
            if (!rig.CanAct) { IsBandaging = false; return; }
            var h = rig.health;
            if (Time.time - h.LastDamageTime > balance.regenDelay) h.Heal(balance.regenPerSecond * Time.deltaTime, balance.regenCap);

            if (IsBandaging)
            {
                if (rig.inputs.fireDown) { IsBandaging = false; Message?.Invoke("붕대 감기를 멈췄다."); }
                else if (BandageProgress >= 1f)
                {
                    IsBandaging = false;
                    Bandages--;
                    h.Heal(balance.bandageHeal);
                }
            }
            else if (rig.inputs.bandageDown) TryBandage();
        }

        public bool TryBandage()
        {
            if (IsBandaging || rig.phone.IsOpen || rig.weapon.Current != Weapon.State.Ready) return false;
            if (Bandages <= 0) { Message?.Invoke("붕대가 없다."); return false; }
            if (rig.health.Current >= rig.health.Max) { Message?.Invoke("다친 곳이 없다."); return false; }
            IsBandaging = true;
            started = Time.time;
            SoundBank.Play2D(SoundId.Bandage, .6f);
            return true;
        }

        public void AddBandages(int count) => Bandages += count;
        public void SetBandages(int count) { Bandages = count; IsBandaging = false; }
    }
}
