using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace WayHome
{
    /// <summary>총구 화염, 예광탄, 탄착, 탄피. 모두 코드로 설정한 파티클이다.</summary>
    [DefaultExecutionOrder(-150)]
    public class Fx : MonoBehaviour
    {
        public Material particleMaterial;   // 정점 색과 투명도를 쓰는 재질
        public Material softMaterial;       // 움직이는 연기 그림
        public Material flashMaterial;      // 총구 화염 그림 네 장
        public Material shellMaterial;
        public Material ammoMaterial;

        [NoAutoStaticsCleanup] static Fx I;
        public static Material AmmoMaterial => I != null ? I.ammoMaterial : null;

        ParticleSystem dust, chips, sparks, blood, shells, flash, breath;
        LineRenderer[] tracers;
        float[] tracerAge;
        int nextTracer;
        Light flashLight;

        void Awake()
        {
            I = this;
            dust = Make("흙먼지", new Color(.40f, .34f, .26f, .60f), 1.1f, .55f, 1.5f, .02f, 2.6f, 9f);
            chips = Make("파편", new Color(.20f, .17f, .13f, 1f), .7f, .022f, 4.2f, 1.3f, 1f);
            chips.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
            sparks = Make("불꽃", new Color(1f, .75f, .35f, 1f), .22f, .025f, 5f, 1.2f, .3f);
            var spark = sparks.GetComponent<ParticleSystemRenderer>(); spark.sharedMaterial = particleMaterial; spark.renderMode = ParticleSystemRenderMode.Stretch; spark.velocityScale = .02f; spark.lengthScale = 1f;
            blood = Make("피격", new Color(.16f, .020f, .016f, .75f), .45f, .26f, 1.1f, .25f, 2.2f, 5f);
            flash = Make("총구 화염", new Color(1f, .80f, .52f, 1f), .042f, .34f, .1f, 0f, 1f);
            flash.GetComponent<ParticleSystemRenderer>().sharedMaterial = flashMaterial; Animate(flash, 2, false, false);
            breath = Make("총구 연기", new Color(.34f, .33f, .32f, .22f), 1.3f, .55f, 1.6f, -.03f, 3f, 2f);
            shells = Make("탄피", new Color(.8f, .62f, .25f, 1f), 1.2f, .009f, 2.2f, 1f, 1f);
            var r = shells.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            var casing = shells.main; casing.startSize3D = true; casing.startSizeX = casing.startSizeZ = .0085f; casing.startSizeY = .018f;
            casing.startRotation3D = true; casing.startRotationX = casing.startRotationY = casing.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var spin = shells.rotationOverLifetime; spin.enabled = true; spin.separateAxes = true; spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(6f, 18f);
            var whole = shells.colorOverLifetime; whole.enabled = false; var even = shells.sizeOverLifetime; even.enabled = false;
            r.sharedMaterial = shellMaterial; r.enableGPUInstancing = false; var still = shells.textureSheetAnimation; still.enabled = false;
            r.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>   // 면 방향이 있어야 황동이 빛을 받는다
                { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Tangent, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });

            tracers = new LineRenderer[24];
            tracerAge = new float[tracers.Length];
            for (int i = 0; i < tracers.Length; i++)
            {
                var line = new GameObject("예광탄").AddComponent<LineRenderer>();
                line.transform.SetParent(transform);
                line.sharedMaterial = particleMaterial;
                line.positionCount = 2;
                line.widthMultiplier = .018f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.enabled = false;
                tracers[i] = line;
            }
            flashLight = new GameObject("화염 빛").AddComponent<Light>();
            flashLight.transform.SetParent(transform);
            flashLight.color = new Color(1f, .7f, .4f);
            flashLight.range = 9f;
            flashLight.intensity = 0f;
        }

        void OnDestroy() { if (I == this) I = null; }

        ParticleSystem Make(string label, Color color, float life, float size, float speed, float gravity, float growth, float drag = 0f)
        {
            var ps = new GameObject(label).AddComponent<ParticleSystem>();
            ps.transform.SetParent(transform);
            ps.Stop();
            var main = ps.main;
            main.playOnAwake = false; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .3f, speed);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 28f; shape.radius = .02f;
            var over = ps.sizeOverLifetime; over.enabled = true;
            over.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f / Mathf.Max(1f, growth), 1, 1f));
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .4f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = softMaterial;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            if (drag > 0f) { var slow = ps.limitVelocityOverLifetime; slow.enabled = true; slow.limit = 100f; slow.drag = drag; slow.multiplyDragByParticleSize = false; slow.multiplyDragByParticleVelocity = false; }
            Animate(ps, 8, true, false);
            return ps;
        }

        /// <summary>한 변이 grid장인 그림판을 쓴다. play면 수명 동안 이어서 보여 주고, 아니면 한 장을 골라 쓴다.</summary>
        public static void Animate(ParticleSystem ps, int grid, bool play, bool anyStart)
        {
            var sheet = ps.textureSheetAnimation; sheet.enabled = true; sheet.numTilesX = sheet.numTilesY = grid; sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = play ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, anyStart ? 1f : .98f)) : new ParticleSystem.MinMaxCurve(0f, .999f);
            if (play && anyStart) sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, .999f);
            ps.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
                { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend });
        }

        void Update()
        {
            flashLight.intensity = Mathf.MoveTowards(flashLight.intensity, 0f, Time.deltaTime * 420f);
            for (int i = 0; i < tracers.Length; i++)
            {
                if (!tracers[i].enabled) continue;
                tracerAge[i] += Time.deltaTime;
                float a = 1f - tracerAge[i] / .07f;
                if (a <= 0f) { tracers[i].enabled = false; continue; }
                tracers[i].startColor = new Color(1f, .85f, .55f, a * .1f);
                tracers[i].endColor = new Color(1f, .85f, .55f, a * .75f);
            }
        }

        static void Burst(ParticleSystem ps, Vector3 position, Vector3 direction, int count)
        {
            ps.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction == Vector3.zero ? Vector3.up : direction));
            ps.Emit(count);
        }

        public static void Impact(Vector3 point, Vector3 normal)
        {
            if (I == null) return;
            Burst(I.dust, point + normal * .05f, normal, 4);
            Burst(I.chips, point + normal * .02f, normal, 7);
            Burst(I.sparks, point + normal * .02f, normal, 3);
        }

        public static void Blood(Vector3 point, Vector3 normal) { if (I != null) Burst(I.blood, point, normal, 4); }

        public static void MuzzleFlash(Vector3 position, Vector3 forward)
        {
            if (I == null) return;
            Burst(I.flash, position, forward, 1);
            Burst(I.breath, position, forward, 1);
            I.flashLight.transform.position = position;
            I.flashLight.intensity = 8f;
        }

        public static void Shell(Vector3 position, Vector3 direction) { if (I != null) Burst(I.shells, position, direction + Vector3.up * .5f, 1); }

        public static void Tracer(Vector3 from, Vector3 to)
        {
            if (I == null) return;
            var line = I.tracers[I.nextTracer];
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startColor = new Color(1f, .85f, .55f, .1f); line.endColor = new Color(1f, .85f, .55f, .75f);
            line.enabled = true;
            I.tracerAge[I.nextTracer] = 0f;
            I.nextTracer = (I.nextTracer + 1) % I.tracers.Length;
        }
    }
}
