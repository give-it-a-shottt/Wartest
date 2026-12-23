using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WayHome
{
    /// <summary>쓰러지는 몸. 숨이 끊기는 순간 뼈마다 무게와 관절을 달아 물리로 무너지게 하고, 멈추면 굳힌다.</summary>
    public class Ragdoll : MonoBehaviour
    {
        public Transform hips, torso, head, gun;
        public Transform upperArmR, forearmR, handR, upperArmL, forearmL, handL, thighR, shinR, footR, thighL, shinL, footL;
        public SkinnedMeshRenderer[] skins;

        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        readonly List<Object> temporary = new List<Object>();

        public bool Settled { get; private set; }

        public void Collapse(Vector3 shot, Vector3 velocity)
        {
            shot.y *= .3f;
            shot = shot.sqrMagnitude < .01f ? -transform.forward : shot.normalized;
            var pelvis = Body(hips, 14f, velocity); Box(hips, new Vector3(0, .02f, 0), new Vector3(.32f, .24f, .24f));
            var chest = Body(torso, 24f, velocity); Box(torso, new Vector3(0, .10f, -.05f), new Vector3(.36f, .38f, .36f));
            var skull = Body(head, 6f, velocity); Ball(head, new Vector3(0, .11f, .02f), .125f);
            Join(chest, pelvis, 28, 24, 22); Join(skull, chest, 32, 40, 24);
            Arm(upperArmR, forearmR, handR, chest, velocity); Arm(upperArmL, forearmL, handL, chest, velocity);
            Leg(thighR, shinR, footR, pelvis, velocity); Leg(thighL, shinL, footL, pelvis, velocity);
            foreach (var s in skins) s.updateWhenOffscreen = true;

            // 맞은 쪽에서 밀리고, 다리는 힘이 풀려 접힌다
            chest.AddForce(shot * 62f, ForceMode.Impulse); chest.AddTorque(Random.insideUnitSphere * 7f, ForceMode.Impulse);
            skull.AddForce(shot * 5f + Vector3.down * 3f, ForceMode.Impulse);
            pelvis.AddForce(shot * 14f + Vector3.down * 12f, ForceMode.Impulse);
            DropGun(velocity, shot);
            StartCoroutine(Freeze());
        }

        void DropGun(Vector3 velocity, Vector3 shot)
        {
            gun.SetParent(transform.parent, true);
            var box = gun.gameObject.AddComponent<BoxCollider>(); box.center = new Vector3(0, -.03f, -.06f); box.size = new Vector3(.05f, .12f, .86f);
            var b = Body(gun, 3.6f, velocity); b.AddForce(shot * 3f + Vector3.up * 1.5f, ForceMode.Impulse); b.AddTorque(Random.insideUnitSphere * .5f, ForceMode.Impulse);
            temporary.Add(box);
            foreach (var other in GetComponentsInChildren<Collider>()) if (other.enabled) Physics.IgnoreCollision(box, other);
        }

        Rigidbody Body(Transform bone, float mass, Vector3 velocity)
        {
            var b = bone.gameObject.AddComponent<Rigidbody>();
            b.mass = mass; b.linearVelocity = velocity; b.linearDamping = .08f; b.angularDamping = .9f; b.maxAngularVelocity = 14f;
            b.interpolation = RigidbodyInterpolation.Interpolate; b.solverIterations = 16; b.solverVelocityIterations = 6; b.maxDepenetrationVelocity = 1.5f;
            bodies.Add(b);
            return b;
        }

        void Arm(Transform upper, Transform fore, Transform hand, Rigidbody chest, Vector3 v)
        {
            var a = Body(upper, 3f, v); Rod(upper, fore, .055f, 0); var b = Body(fore, 2.2f, v); Rod(fore, hand, .045f, .07f);
            Join(a, chest, 70, 60, 60); Hinge(b, a, upper, fore, hand);
        }

        void Leg(Transform thigh, Transform shin, Transform foot, Rigidbody pelvis, Vector3 v)
        {
            var a = Body(thigh, 8f, v); Rod(thigh, shin, .075f, 0); var b = Body(shin, 4.5f, v); Rod(shin, foot, .055f, .03f);
            Join(a, pelvis, 55, 38, 25); Hinge(b, a, thigh, shin, foot);
        }

        // ---- 충돌체. 뼈의 축과 상관없이 몸의 방향에 맞춰 둔다
        Transform Holder(Transform bone, Vector3 position, Quaternion rotation)
        {
            var t = new GameObject("쓰러짐 충돌체") { layer = Layers.Enemy }.transform;
            t.SetParent(bone, false); t.SetPositionAndRotation(position, rotation); temporary.Add(t.gameObject); return t;
        }
        void Box(Transform bone, Vector3 offset, Vector3 size) { var r = transform.rotation; Holder(bone, bone.position + r * offset, r).gameObject.AddComponent<BoxCollider>().size = size; }
        void Ball(Transform bone, Vector3 offset, float radius) => Holder(bone, bone.position + transform.rotation * offset, transform.rotation).gameObject.AddComponent<SphereCollider>().radius = radius;
        void Rod(Transform from, Transform to, float radius, float extra)
        {
            Vector3 d = to.position - from.position; float length = d.magnitude + extra;
            var c = Holder(from, from.position + d.normalized * length * .5f, Quaternion.FromToRotation(Vector3.up, d)).gameObject.AddComponent<CapsuleCollider>();
            c.radius = radius; c.height = Mathf.Max(length, radius * 2f);
        }

        // ---- 관절
        static ConfigurableJoint Link(Rigidbody body, Rigidbody parent, Vector3 axis, Vector3 second)
        {
            var j = body.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody = parent; j.anchor = Vector3.zero; j.axis = body.transform.InverseTransformDirection(axis); j.secondaryAxis = body.transform.InverseTransformDirection(second);
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked; j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
            j.projectionMode = JointProjectionMode.PositionAndRotation; j.projectionDistance = .03f; j.enablePreprocessing = false;
            j.rotationDriveMode = RotationDriveMode.Slerp; j.slerpDrive = new JointDrive { positionDamper = 2.2f, maximumForce = 60f };       // 근육이 조금 버틴다
            return j;
        }
        void Join(Rigidbody body, Rigidbody parent, float bend, float side, float twist)
        {
            var j = Link(body, parent, transform.right, transform.up);
            j.lowAngularXLimit = new SoftJointLimit { limit = -bend }; j.highAngularXLimit = new SoftJointLimit { limit = bend };
            j.angularYLimit = new SoftJointLimit { limit = twist }; j.angularZLimit = new SoftJointLimit { limit = side };
        }
        /// 무릎과 팔꿈치는 접히는 쪽으로만 돈다. 지금 접힌 각도를 재서 남은 범위를 정한다
        void Hinge(Rigidbody body, Rigidbody parent, Transform a, Transform b, Transform c)
        {
            Vector3 u = b.position - a.position, w = c.position - b.position, axis = Vector3.Cross(u, w);
            float now = Vector3.Angle(u, w);
            if (now < 4f) axis = transform.right;
            var j = Link(body, parent, axis.normalized, w.normalized);
            // 유니티의 X 제한은 부호가 반대라 뒤집어 넣는다
            j.lowAngularXLimit = new SoftJointLimit { limit = -Mathf.Max(5f, 135f - now) }; j.highAngularXLimit = new SoftJointLimit { limit = now };
            j.angularYLimit = j.angularZLimit = new SoftJointLimit { limit = 5f };
        }

        IEnumerator Freeze()
        {
            float limit = Time.time + 7f, still = 0f;
            while (Time.time < limit && still < .6f)
            {
                yield return new WaitForSeconds(.2f);
                bool quiet = true;
                foreach (var b in bodies) if (b.linearVelocity.sqrMagnitude > .012f) quiet = false;
                still = quiet ? still + .2f : 0f;
            }
            foreach (var b in bodies) { foreach (var j in b.GetComponents<ConfigurableJoint>()) Destroy(j); }
            yield return null;
            foreach (var b in bodies) Destroy(b);
            foreach (var o in temporary) Destroy(o);
            bodies.Clear(); temporary.Clear(); Settled = true;
        }
    }
}
