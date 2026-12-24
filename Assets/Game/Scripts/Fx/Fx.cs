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
        public Material fireMaterial;       // 움직이는 불길 그림
        public Material blastMaterial;      // 부풀었다가 검은 연기로 식는 불덩이. 없으면 불길 그림을 쓴다
        public Material shellMaterial;
        public Material ammoMaterial;

        [NoAutoStaticsCleanup] static Fx I;
        public static Material AmmoMaterial => I != null ? I.ammoMaterial : null;

        ParticleSystem dust, chips, sparks, blood, shells, flash, breath;
        ParticleSystem fireball, blast, column, debris, haze, smoke;
        Light blastLight;
        float blastGlow;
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

            // 포탄이 떨어질 때: 불덩이, 치솟는 흙먼지, 튀는 조각, 천천히 가라앉는 먼지
            fireball = Make("폭발 불덩이", new Color(1f, .62f, .30f, 1f), .55f, 6.5f, 5f, -.05f, 2.6f, 4f); fireball.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMaterial;
            column = Make("폭발 먼지", new Color(.30f, .25f, .20f, .85f), 7.5f, 9f, 11f, .10f, 3.4f, 1.9f); var wide = column.shape; wide.angle = 34f; wide.radius = .8f;
            debris = Make("폭발 조각", new Color(.17f, .15f, .13f, 1f), 2.4f, .16f, 17f, 1.7f, 1f); debris.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial; wide = debris.shape; wide.angle = 52f;
            haze = Make("천장 먼지", new Color(.40f, .40f, .39f, .13f), 6f, 2.4f, .5f, .035f, 2.2f, .9f); wide = haze.shape; wide.shapeType = ParticleSystemShapeType.Box; wide.scale = new Vector3(1f, 1f, .1f);
            smoke = Make("연기", Color.gray, 2f, 1f, 0f, -.01f, 2.4f, .7f); var many = smoke.main; many.maxParticles = 1400;
            blast = Make("폭발", Color.white, 1.7f, 9.5f, 3.2f, -.03f, 1.35f, 2.2f); blast.GetComponent<ParticleSystemRenderer>().sharedMaterial = blastMaterial != null ? blastMaterial : fireMaterial; var plain = blast.colorOverLifetime; plain.enabled = false;
            foreach (var big in new[] { fireball, blast, column, smoke }) big.GetComponent<ParticleSystemRenderer>().maxParticleSize = 5f;
            blastLight = new GameObject("폭발 빛").AddComponent<Light>();
            blastLight.transform.SetParent(transform); blastLight.color = new Color(1f, .62f, .34f); blastLight.range = 45f; blastLight.intensity = 0f;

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
            if (blastGlow > 0f || blastLight.enabled) { blastGlow = Mathf.MoveTowards(blastGlow, 0f, Time.deltaTime * 2.4f); blastLight.intensity = blastGlow * blastGlow * 900f; blastLight.enabled = blastGlow > 0f; }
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

        /// 알갱이의 크기와 속도를 이번 한 번만 키워서 뿌린다
        static void Burst(ParticleSystem ps, Vector3 position, int count, float size, float speed)
        {
            var main = ps.main;
            ParticleSystem.MinMaxCurve wasSize = main.startSize, wasSpeed = main.startSpeed;
            main.startSize = new ParticleSystem.MinMaxCurve(wasSize.constantMin * size, wasSize.constantMax * size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(wasSpeed.constantMin * speed, wasSpeed.constantMax * speed);
            Burst(ps, position, Vector3.up, count);
            main.startSize = wasSize; main.startSpeed = wasSpeed;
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

        /// <summary>연기 한 덩이. 로켓의 꼬리, 부서진 전차, 달리는 전차의 흙먼지에 쓴다.</summary>
        public static void Smoke(Vector3 position, Vector3 velocity, float size, float life) => Smoke(position, velocity, size, life, new Color(.55f, .53f, .50f, .42f));
        public static void Smoke(Vector3 position, Vector3 velocity, float size, float life, Color color)
        {
            if (I != null) I.smoke.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity, startSize = size, startLifetime = life, startColor = color, applyShapeToPosition = false }, 1);
        }
        /// <summary>작은 불길 하나.</summary>
        public static void Flame(Vector3 position, float size) { if (I != null) I.fireball.Emit(new ParticleSystem.EmitParams { position = position, velocity = Vector3.up * 1.6f, startSize = size, rotation = 0f, startLifetime = Random.Range(.5f, .9f), applyShapeToPosition = false }, 1); }
        /// <summary>대포를 쏜 자리: 큰 화염과 앞으로 뿜는 연기.</summary>
        public static void Cannon(Vector3 muzzle, Vector3 forward)
        {
            if (I == null) return; for (int i = 0; i < 3; i++) I.fireball.Emit(new ParticleSystem.EmitParams { position = muzzle + forward * (.4f + i * .9f), velocity = forward * 9f, startSize = 2.6f - i * .5f, startLifetime = .16f + i * .05f, applyShapeToPosition = false }, 1);
            for (int i = 0; i < 9; i++) Smoke(muzzle + forward * (i * .5f), forward * Random.Range(3f, 13f) + Random.insideUnitSphere * 1.6f, Random.Range(1.6f, 3.2f), Random.Range(1.6f, 3.4f), new Color(.52f, .49f, .45f, .40f));
            I.blastLight.transform.position = muzzle; I.blastLight.range = 38f; I.blastGlow = Mathf.Max(I.blastGlow, .75f);
        }

        /// <summary>포탄 한 발. 소리는 내지 않는다. amount는 알갱이의 수, scale은 불덩이와 먼지 기둥의 크기.</summary>
        public static void Explosion(Vector3 point, float amount = 1f, float scale = 1f)
        {
            if (I == null) return;
            if (I.blastMaterial != null) Burst(I.blast, point + Vector3.up * (1.6f * scale), Mathf.Max(3, Mathf.RoundToInt(6 * amount)), scale, scale); else Burst(I.fireball, point + Vector3.up * .6f, Mathf.RoundToInt(9 * amount), scale, scale);
            Burst(I.column, point + Vector3.up * .3f, Mathf.RoundToInt(26 * amount), scale, scale);
            Burst(I.debris, point + Vector3.up * .5f, Mathf.RoundToInt(70 * amount), Mathf.Sqrt(scale), Mathf.Sqrt(scale));
            I.blastLight.transform.position = point + Vector3.up * 3f * scale; I.blastLight.range = 45f * scale; I.blastGlow = Mathf.Sqrt(scale);
        }

        /// <summary>흔들린 천장에서 떨어지는 먼지. 넓은 방에 골고루 뿌린다.</summary>
        public static void CeilingDust(Vector3 center, Vector2 size, int count)
        {
            if (I == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 at = center + new Vector3(Random.Range(-.5f, .5f) * size.x, 0f, Random.Range(-.5f, .5f) * size.y);
                Burst(I.haze, at + Vector3.down * .5f, Vector3.down, 1); Burst(I.chips, at, Vector3.down, 4);
            }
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
