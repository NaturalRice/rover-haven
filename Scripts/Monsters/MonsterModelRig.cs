using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    [Serializable]
    public class MonsterPartMaterial
    {
        public string node;          // 契约节点名（如 Body / LegFL_Upper）
        public Material material;    // 高低模共用材质
    }

    /// <summary>
    /// 分段怪物的程序化动画（无骨骼）：靠分段节点旋转模拟行走/攻击/死亡。
    /// 支持两种体型，按节点自动识别：
    ///   双足（丧尸）：Body / Head / ArmL|ArmR_Upper|Lower|Hand / LegL|LegR_Upper|Lower|Foot
    ///   四足（野兽）：Body / Head / Horn / Tail / LegFL|FR|BL|BR_Upper|Lower|Foot
    ///
    /// 接入约定（SPEC 附录 A2）：
    /// - FBX 内各部件平铺（都是根的子节点），引擎按链建立父子关系（保持世界姿态）；
    /// - 每段枢轴必须在关节处，转动上段即带动整条肢体；
    /// - 节点名支持小写别名（body / leg_fl_upper），装配时统一归一化为契约名。
    ///
    /// 轴向：模型根 (270,0,0) 时，节点局部 X = 世界左右轴（四肢前后摆），
    /// 局部 Z = 世界竖直轴（身体/尾巴左右摆），局部 Y = 世界前后轴。
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class MonsterModelRig : MonoBehaviour
    {
        enum Kind { Biped, Quadruped, Hexapod }
        Kind kind = Kind.Biped;

        Transform body, head, horn, tail;
        Transform segA, segB, segC, antL, antR, eyes;
        readonly Transform[] hexUpper = new Transform[6];
        readonly Transform[] hexLower = new Transform[6];
        readonly Transform[] hexFoot = new Transform[6];
        Transform armLUpper, armLLower, armLHand, armRUpper, armRLower, armRHand;
        Transform legLUpper, legLLower, legLFoot, legRUpper, legRLower, legRFoot;
        Transform legFLUpper, legFLLower, legFLFoot, legFRUpper, legFRLower, legFRFoot;
        Transform legBLUpper, legBLLower, legBLFoot, legBRUpper, legBRLower, legBRFoot;

        readonly Dictionary<Transform, Quaternion> baseRot = new Dictionary<Transform, Quaternion>();

        float phase;
        float locomotion;
        float attackTimer;
        float attackDuration = 0.45f;
        float swaySeed;
        bool dead;

        /// <summary>双足手臂前伸基础角（丧尸姿势），度。</summary>
        public float armForwardAngle = 62f;

        public static MonsterModelRig Build(GameObject modelRoot, List<MonsterPartMaterial> materials)
        {
            var rig = modelRoot.AddComponent<MonsterModelRig>();
            rig.NormalizeNames();
            rig.ApplyMaterials(materials);
            rig.DetectKind();
            rig.AssembleSkeleton();
            rig.CacheJoints();
            rig.swaySeed = UnityEngine.Random.value * 10f;
            return rig;
        }

        /// <summary>小写别名 → 契约名（美术可用任意大小写风格交付）。</summary>
        void NormalizeNames()
        {
            var alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "body", "Body" }, { "head", "Head" }, { "horn", "Horn" }, { "tail", "Tail" },
                { "leg_fl_upper", "LegFL_Upper" }, { "leg_fl_lower", "LegFL_Lower" }, { "leg_fl_foot", "LegFL_Foot" },
                { "leg_fr_upper", "LegFR_Upper" }, { "leg_fr_lower", "LegFR_Lower" }, { "leg_fr_foot", "LegFR_Foot" },
                { "leg_bl_upper", "LegBL_Upper" }, { "leg_bl_lower", "LegBL_Lower" }, { "leg_bl_foot", "LegBL_Foot" },
                { "leg_br_upper", "LegBR_Upper" }, { "leg_br_lower", "LegBR_Lower" }, { "leg_br_foot", "LegBR_Foot" },
                { "sega", "SegA" }, { "segb", "SegB" }, { "segc", "SegC" },
                { "antl", "AntL" }, { "antr", "AntR" }, { "eyes", "Eyes" },
            };
            // 六足别名（leg_l0_upper → LegL0_Upper）
            foreach (var side in new[] { "l", "r" })
                for (int i = 0; i < 3; i++)
                    foreach (var seg in new[] { "upper", "lower", "foot" })
                        alias["leg_" + side + i + "_" + seg] = "Leg" + char.ToUpper(side[0]) + i + "_" + char.ToUpper(seg[0]) + seg.Substring(1);
            var all = GetComponentsInChildren<Transform>(true);
            foreach (var t in all)
            {
                if (t == transform) continue;
                if (alias.TryGetValue(t.name, out var canonical)) t.name = canonical;
            }
        }

        void ApplyMaterials(List<MonsterPartMaterial> materials)
        {
            if (materials == null) return;
            foreach (var pm in materials)
            {
                if (pm == null || pm.material == null || string.IsNullOrEmpty(pm.node)) continue;
                var t = FindDeep(transform, pm.node);
                if (t == null) continue;
                var r = t.GetComponentInChildren<MeshRenderer>();
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = pm.material;
                r.sharedMaterials = mats;
            }
        }

        void DetectKind()
        {
            if (FindDeep(transform, "LegL0_Upper") != null) kind = Kind.Hexapod;
            else if (FindDeep(transform, "LegFL_Upper") != null) kind = Kind.Quadruped;
            else kind = Kind.Biped;
        }

        /// <summary>按体型搭骨架：躯干为根，头/角/尾/触角与腿链挂到其下（保持世界姿态）。</summary>
        void AssembleSkeleton()
        {
            if (kind == Kind.Hexapod) { AssembleHexapod(); return; }

            body = FindDeep(transform, "Body");
            Transform root = body != null ? body : transform;

            head = FindDeep(transform, "Head");
            if (head != null && head.parent != root) head.SetParent(root, true);

            if (kind == Kind.Quadruped)
            {
                horn = FindDeep(transform, "Horn");
                if (horn != null && head != null && horn.parent != head) horn.SetParent(head, true);
                tail = FindDeep(transform, "Tail");
                if (tail != null && tail.parent != root) tail.SetParent(root, true);

                Chain(root, "LegFL_Upper", "LegFL_Lower", "LegFL_Foot");
                Chain(root, "LegFR_Upper", "LegFR_Lower", "LegFR_Foot");
                Chain(root, "LegBL_Upper", "LegBL_Lower", "LegBL_Foot");
                Chain(root, "LegBR_Upper", "LegBR_Lower", "LegBR_Foot");
            }
            else
            {
                // 玩家角色独有：背包跟随躯干（怪物无此节点，FindDeep 返回 null 无副作用）
                var backpack = FindDeep(transform, "Backpack");
                if (backpack != null && backpack.parent != root) backpack.SetParent(root, true);

                Chain(root, "ArmL_Upper", "ArmL_Lower", "ArmL_Hand");
                Chain(root, "ArmR_Upper", "ArmR_Lower", "ArmR_Hand");
                Chain(root, "LegL_Upper", "LegL_Lower", "LegL_Foot");
                Chain(root, "LegR_Upper", "LegR_Lower", "LegR_Foot");
            }
        }

        void Chain(Transform root, params string[] names)
        {
            Transform parent = root;
            foreach (var n in names)
            {
                var t = FindDeep(transform, n);
                if (t == null) continue;
                if (t.parent != parent) t.SetParent(parent, true);
                parent = t;
            }
        }

        /// <summary>
        /// 六足（昆虫）：SegB 胸部为躯干根，SegA 头（挂触角/眼）、SegC 腹部、六条腿链挂其下。
        /// 腿索引 0..5 = L0,L1,L2,R0,R1,R2（0=前足，1=中足，2=后足）。
        /// </summary>
        void AssembleHexapod()
        {
            segB = FindDeep(transform, "SegB");
            segA = FindDeep(transform, "SegA");
            segC = FindDeep(transform, "SegC");
            body = segB;

            Transform root = segB != null ? segB : transform;
            if (segA != null && segA.parent != root) segA.SetParent(root, true);
            if (segC != null && segC.parent != root) segC.SetParent(root, true);

            head = segA;
            antL = FindDeep(transform, "AntL");
            antR = FindDeep(transform, "AntR");
            eyes = FindDeep(transform, "Eyes");
            Transform headRoot = segA != null ? segA : root;
            if (antL != null && antL.parent != headRoot) antL.SetParent(headRoot, true);
            if (antR != null && antR.parent != headRoot) antR.SetParent(headRoot, true);
            if (eyes != null && eyes.parent != headRoot) eyes.SetParent(headRoot, true);

            for (int i = 0; i < 3; i++)
            {
                Chain(root, "LegL" + i + "_Upper", "LegL" + i + "_Lower", "LegL" + i + "_Foot");
                Chain(root, "LegR" + i + "_Upper", "LegR" + i + "_Lower", "LegR" + i + "_Foot");
            }
        }

        void CacheJoints()
        {
            armLUpper = FindDeep(transform, "ArmL_Upper"); armLLower = FindDeep(transform, "ArmL_Lower"); armLHand = FindDeep(transform, "ArmL_Hand");
            armRUpper = FindDeep(transform, "ArmR_Upper"); armRLower = FindDeep(transform, "ArmR_Lower"); armRHand = FindDeep(transform, "ArmR_Hand");
            legLUpper = FindDeep(transform, "LegL_Upper"); legLLower = FindDeep(transform, "LegL_Lower"); legLFoot = FindDeep(transform, "LegL_Foot");
            legRUpper = FindDeep(transform, "LegR_Upper"); legRLower = FindDeep(transform, "LegR_Lower"); legRFoot = FindDeep(transform, "LegR_Foot");
            legFLUpper = FindDeep(transform, "LegFL_Upper"); legFLLower = FindDeep(transform, "LegFL_Lower"); legFLFoot = FindDeep(transform, "LegFL_Foot");
            legFRUpper = FindDeep(transform, "LegFR_Upper"); legFRLower = FindDeep(transform, "LegFR_Lower"); legFRFoot = FindDeep(transform, "LegFR_Foot");
            legBLUpper = FindDeep(transform, "LegBL_Upper"); legBLLower = FindDeep(transform, "LegBL_Lower"); legBLFoot = FindDeep(transform, "LegBL_Foot");
            legBRUpper = FindDeep(transform, "LegBR_Upper"); legBRLower = FindDeep(transform, "LegBR_Lower"); legBRFoot = FindDeep(transform, "LegBR_Foot");
            for (int i = 0; i < 3; i++)
            {
                hexUpper[i] = FindDeep(transform, "LegL" + i + "_Upper");
                hexLower[i] = FindDeep(transform, "LegL" + i + "_Lower");
                hexFoot[i] = FindDeep(transform, "LegL" + i + "_Foot");
                hexUpper[i + 3] = FindDeep(transform, "LegR" + i + "_Upper");
                hexLower[i + 3] = FindDeep(transform, "LegR" + i + "_Lower");
                hexFoot[i + 3] = FindDeep(transform, "LegR" + i + "_Foot");
            }

            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t != transform) baseRot[t] = t.localRotation;
        }

        Quaternion Base(Transform t) => t != null && baseRot.TryGetValue(t, out var q) ? q : Quaternion.identity;

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        // ---- 外部驱动 ----

        public void SetLocomotion(float amount01) { locomotion = Mathf.Clamp01(amount01); }

        public void PlayAttack() { if (!dead) attackTimer = attackDuration; }

        public void PlayDeath() { dead = true; }

        // ---- 程序化动画 ----

        void LateUpdate()
        {
            if (dead) return;

            float dt = Time.deltaTime;
            phase += dt * (2.2f + 3.4f * locomotion);
            if (phase > Mathf.PI * 2f) phase -= Mathf.PI * 2f;

            float punch = 0f;
            if (attackTimer > 0f)
            {
                attackTimer -= dt;
                float t01 = 1f - Mathf.Clamp01(attackTimer / attackDuration);
                punch = Mathf.Sin(t01 * Mathf.PI);   // 0→1→0
            }

            if (kind == Kind.Hexapod) AnimateHexapod(punch);
            else if (kind == Kind.Quadruped) AnimateQuadruped(punch);
            else AnimateBiped(punch);
        }

        /// <summary>
        /// 六足（昆虫）：三足步态（L0+R1+L2 同相 / R0+L1+R2 反相）。
        /// 腿外张，故摆动绕局部 Z（=世界竖直，前后扫腿）、抬腿绕局部 Y（=世界前后轴）；
        /// 左右两侧符号相反，才能让两侧足端朝同一世界方向移动。
        /// </summary>
        void AnimateHexapod(float punch)
        {
            float s = Mathf.Sin(phase);
            float swingAmp = 5f + 16f * locomotion;
            float liftAmp = 3f + 12f * locomotion;

            for (int i = 0; i < 6; i++)
            {
                bool left = i < 3;
                int idx = left ? i : i - 3;           // 0前足 1中足 2后足
                // 三足分组：左侧前/后 + 右侧中 为一组
                bool groupA = left ? (idx != 1) : (idx == 1);
                float ph = groupA ? s : -s;
                float sideSign = left ? 1f : -1f;

                // 攻击：前足抬起前扑
                float attackLift = (idx == 0) ? punch * 16f : 0f;

                float swing = ph * swingAmp * sideSign;
                float lift = (Mathf.Max(0f, ph) * liftAmp + attackLift) * sideSign;

                Set3(hexUpper[i], 0f, lift, swing);
                Set3(hexLower[i], 0f, -lift * 0.55f, -swing * 0.3f);
                Set3(hexFoot[i], 0f, -lift * 0.25f, 0f);
            }

            // 胸部：轻微起伏 + 侧摆
            Set(segB, Mathf.Sin(phase * 2f) * (0.8f + 2f * locomotion) + punch * 5f,
                      s * (0.8f + 1.8f * locomotion));
            // 头：点头 + 攻击前探
            Set(segA, -Mathf.Sin(phase * 2f) * (1f + 2f * locomotion) - punch * 12f,
                      Mathf.Sin(phase + 0.4f + swaySeed) * (1.5f + 2.5f * locomotion));
            // 腹部：左右摆 + 上下起伏
            Set(segC, Mathf.Sin(phase * 1.6f + swaySeed) * (1.5f + 3f * locomotion),
                      Mathf.Sin(phase + swaySeed) * (3f + 7f * locomotion));
            // 触角：摆动
            Set(antL, Mathf.Sin(phase * 1.9f + swaySeed) * (4f + 8f * locomotion),
                      Mathf.Sin(phase * 1.3f + swaySeed) * (6f + 12f * locomotion));
            Set(antR, Mathf.Sin(phase * 1.9f + swaySeed + 1.1f) * (4f + 8f * locomotion),
                      Mathf.Sin(phase * 1.3f + swaySeed + 1.1f) * (6f + 12f * locomotion));
        }

        void Set3(Transform t, float angleX, float angleY, float angleZ)
        {
            if (t == null) return;
            t.localRotation = Base(t) * Quaternion.Euler(angleX, angleY, angleZ);
        }

        /// <summary>双足（丧尸）：交替摆腿摆臂 + 前伸姿势 + 攻击前刺。</summary>
        void AnimateBiped(float punch)
        {
            float swing = Mathf.Sin(phase);
            float legAmp = 8f + 26f * locomotion;
            float armAmp = 4f + 12f * locomotion;
            float armPose = -armForwardAngle;
            float punchDeg = punch * 55f;
            float lean = punch * 10f;

            float kneeL = Mathf.Max(0f, -swing) * (10f + 30f * locomotion);
            float kneeR = Mathf.Max(0f, swing) * (10f + 30f * locomotion);

            Set(legLUpper, swing * legAmp, 0f);
            Set(legLLower, kneeL, 0f);
            Set(legLFoot, -kneeL * 0.45f, 0f);
            Set(legRUpper, -swing * legAmp, 0f);
            Set(legRLower, kneeR, 0f);
            Set(legRFoot, -kneeR * 0.45f, 0f);

            Set(armLUpper, armPose - punchDeg - swing * armAmp, 0f);
            Set(armRUpper, armPose - punchDeg + swing * armAmp, 0f);
            Set(armLLower, -12f - Mathf.Abs(swing) * 6f + punchDeg * 0.25f, 0f);
            Set(armRLower, -12f - Mathf.Abs(swing) * 6f + punchDeg * 0.25f, 0f);
            Set(armLHand, -6f, 0f);
            Set(armRHand, -6f, 0f);

            Set(body, lean, swing * (1.2f + 2.4f * locomotion));
            Set(head, -lean * 0.6f, Mathf.Sin(phase + 0.6f + swaySeed) * (1.5f + 2.5f * locomotion));
        }

        /// <summary>四足（野兽）：对角步态 + 躯干起伏 + 尾巴摆动 + 扑咬。</summary>
        void AnimateQuadruped(float punch)
        {
            float s = Mathf.Sin(phase);
            float amp = 10f + 30f * locomotion;
            // 对角步态：左前+右后同相，右前+左后反相
            float swingA = s * amp;
            float swingB = -s * amp;

            float kneeA = Mathf.Max(0f, -s) * (12f + 34f * locomotion);
            float kneeB = Mathf.Max(0f, s) * (12f + 34f * locomotion);

            // 攻击：前肢抬起前扑、头下压撕咬
            float rear = -punch * 38f;
            float bite = punch * 26f;

            Set(legFLUpper, swingA + rear, 0f);
            Set(legFLLower, kneeA - punch * 20f, 0f);
            Set(legFLFoot, -kneeA * 0.4f, 0f);

            Set(legFRUpper, swingB + rear, 0f);
            Set(legFRLower, kneeB - punch * 20f, 0f);
            Set(legFRFoot, -kneeB * 0.4f, 0f);

            Set(legBLUpper, swingB, 0f);
            Set(legBLLower, kneeB, 0f);
            Set(legBLFoot, -kneeB * 0.4f, 0f);

            Set(legBRUpper, swingA, 0f);
            Set(legBRLower, kneeA, 0f);
            Set(legBRFoot, -kneeA * 0.4f, 0f);

            // 躯干：奔跑起伏（绕X俯仰）+ 左右摆（绕Z）
            float gallop = Mathf.Sin(phase * 2f) * (1.5f + 4f * locomotion);
            Set(body, gallop + punch * 8f, s * (1.5f + 3f * locomotion));

            // 头：随步伐点头 + 攻击下压
            Set(head, -gallop * 0.7f + bite, Mathf.Sin(phase + 0.5f + swaySeed) * (2f + 3f * locomotion));

            // 尾：左右摆（绕Z=世界竖直）+ 轻微上下
            Set(tail, Mathf.Sin(phase * 1.3f + swaySeed) * (3f + 5f * locomotion),
                      Mathf.Sin(phase + swaySeed) * (8f + 16f * locomotion));
        }

        void Set(Transform t, float angleX, float angleZ)
        {
            if (t == null) return;
            t.localRotation = Base(t) * Quaternion.Euler(angleX, 0f, angleZ);
        }
    }
}
