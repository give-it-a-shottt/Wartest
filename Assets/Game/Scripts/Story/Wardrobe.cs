using System;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace WayHome
{
    /// <summary>
    /// 사람의 옷장. 모든 사람이 같은 뼈대를 쓰므로, 장면에 있는 한 사람의 겉모양만 바꿔 다른 사람으로 만든다.
    /// Resources/Wardrobe.asset에 이름마다 모양과 재질이 들어 있다 (편집기의 병사 굽기가 만든다).
    /// </summary>
    public class Wardrobe : ScriptableObject
    {
        [Serializable] public class Look { public string name; public Mesh[] shapes; public Material[] skins; public string[] bones; }
        public Look[] looks = new Look[0];
        [NoAutoStaticsCleanup] static Wardrobe one;
        public static readonly string[] Reserves = { "ManAlly", "ManAllyF", "ManAllyC", "ManAllyB", "ManAllyD", "ManAllyE" }, Foes = { "ManFoeA", "ManFoeF", "ManFoeC", "ManFoeH", "ManFoeG", "ManFoeB", "ManFoeI", "ManFoeJ", "Soldier" };

        public static void Dress(Component who, string name)
        {
            if (who == null) return; if (one == null) one = Resources.Load<Wardrobe>("Wardrobe"); var look = one != null ? one.looks.FirstOrDefault(l => l.name == name) : null; if (look == null) { Debug.LogWarning($"옷장에 없는 사람: {name}"); return; }
            foreach (var s in who.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int k = s.name.IndexOf("_LOD", StringComparison.Ordinal); if (k < 0) continue; int level = s.name[k + 4] - '0'; if (level < 0 || level >= look.shapes.Length) continue;
                var have = s.bones; var bones = look.bones.Select(n => Array.Find(have, b => b != null && b.name == n)).ToArray(); if (bones.Any(b => b == null)) { Debug.LogWarning($"뼈가 맞지 않는다: {name}"); return; }
                s.sharedMesh = look.shapes[level]; s.bones = bones; s.sharedMaterials = look.skins; s.name = name + s.name.Substring(k);
            }
        }
    }
}
