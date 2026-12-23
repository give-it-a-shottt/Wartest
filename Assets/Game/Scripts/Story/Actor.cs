using System.Collections;
using UnityEngine;

namespace WayHome
{
    /// <summary>이야기 속 사람. 플레이어를 바라보고 서 있다가 정해진 길을 걸어 나간다.</summary>
    public class Actor : MonoBehaviour
    {
        public FigureAnimator figure;
        [Tooltip("걸어 나가는 길. 마지막 점에 닿으면 사라진다.")] public Vector3[] path;
        public float speed = 1.45f;
        [Tooltip("서 있는 동안 몸을 막는 충돌체. 걸어 나갈 때는 문에서 플레이어를 막지 않게 끈다.")] public Collider solid;

        PlayerRig watched;
        bool turning;

        public void LookAt(PlayerRig rig) { watched = rig; figure.gaze = rig.controller.cam.transform; }
        public void Leave() { watched = null; figure.gaze = null; if (solid != null) solid.enabled = false; StopAllCoroutines(); StartCoroutine(Walk()); }

        void Update()
        {
            if (watched == null) return;
            Vector3 to = watched.transform.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude < .2f) return;
            turning = Vector3.Angle(transform.forward, to) > (turning ? 6f : 38f);      // 고개가 먼저 돌고, 많이 비켜서면 몸도 따라 돈다
            if (turning) Turn(to, 110f);
        }

        void Turn(Vector3 to, float degrees) => transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), degrees * Time.deltaTime);

        IEnumerator Walk()
        {
            float now = 0f;
            foreach (var p in path)
                while (true)
                {
                    Vector3 to = p - transform.position; to.y = 0f;
                    if (to.magnitude < .25f) break;
                    Turn(to, 260f);
                    float facing = Mathf.InverseLerp(100f, 20f, Vector3.Angle(transform.forward, to));      // 돌아선 다음에 발을 뗀다
                    now = Mathf.MoveTowards(now, speed * facing, 3f * Time.deltaTime);
                    transform.position += transform.forward * (now * Time.deltaTime);
                    figure.speed = now;
                    yield return null;
                }
            gameObject.SetActive(false);
        }
    }
}
