using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace WayHome
{
    /// <summary>장면이 시작될 때 충돌체를 모아 적이 걸을 길을 만든다. 맵을 고쳐도 따로 구울 필요가 없다.</summary>
    [DefaultExecutionOrder(-200)]
    public class RuntimeNavMesh : MonoBehaviour
    {
        public Bounds area = new Bounds(new Vector3(0, 5, 50), new Vector3(100, 30, 180));
        NavMeshDataInstance instance;

        void Awake()
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(area, Layers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component is Collider c && c.isTrigger);
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = .35f; settings.agentHeight = 1.8f; settings.agentClimb = .35f;
            instance = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity));
        }

        void OnDestroy() => instance.Remove();
    }
}
