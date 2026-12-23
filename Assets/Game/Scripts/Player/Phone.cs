using System;
using System.Collections.Generic;
using UnityEngine;

namespace WayHome
{
    [Serializable] public struct PhoneMessage { public string sender, time, body; }

    /// <summary>휴대폰의 상태: 화면, 손전등, 메시지, 배터리. 그리는 일은 PhoneView가 한다.</summary>
    public class Phone : MonoBehaviour
    {
        public GameBalance balance;
        public PlayerRig rig;
        public Light flashlight;

        public float Battery { get; private set; }
        public bool IsOpen { get; private set; }
        public bool LightOn => flashlight.enabled;
        public bool ShowingMessages { get; private set; }
        public int Unread { get; private set; }
        public IReadOnlyList<PhoneMessage> Messages => messages;
        public event Action<PhoneMessage> Received;

        readonly List<PhoneMessage> messages = new List<PhoneMessage>();

        void Awake() { Battery = balance.startBattery; flashlight.enabled = false; }

        void Update()
        {
            if (!rig.CanAct) return;
            var input = rig.inputs;
            if (input.phoneDown) Toggle();
            if (input.lightDown) ToggleLight();
            if (IsOpen && input.fireDown) ShowMessages(!ShowingMessages);
            Drain(Time.deltaTime);
        }

        public void Drain(float seconds)
        {
            float perMinute = balance.idleDrainPerMinute
                + (IsOpen ? balance.screenDrainPerMinute : 0f) + (LightOn ? balance.lightDrainPerMinute : 0f);
            Battery = Mathf.Max(0f, Battery - perMinute * seconds / 60f);
            if (Battery <= 0f) flashlight.enabled = false;   // 화면은 꺼진 채로 들고 있을 수 있다
        }

        public void Toggle()
        {
            if (!IsOpen && (rig.weapon.Current != Weapon.State.Ready || rig.vitals.IsBandaging)) return;
            IsOpen = !IsOpen;
            SoundBank.Play2D(SoundId.PhoneTap, .5f);
            if (IsOpen) ShowMessages(Unread > 0);
        }

        public void ToggleLight()
        {
            if (!LightOn && Battery <= 0f) { Hud.Say("배터리가 없다."); return; }
            flashlight.enabled = !flashlight.enabled;
            SoundBank.Play2D(SoundId.PhoneTap, .5f);
        }

        public void ShowMessages(bool show)
        {
            ShowingMessages = show;
            if (show && Battery > 0f) Unread = 0;
        }

        public void Receive(PhoneMessage message)
        {
            messages.Add(message);
            if (Battery > 0f)
            {
                SoundBank.Play2D(SoundId.PhoneBuzz, .7f);
                Received?.Invoke(message);
            }
            if (!(IsOpen && ShowingMessages)) Unread++;
        }

        public void Charge(float amount) => Battery = Mathf.Clamp01(Battery + amount);
    }
}
