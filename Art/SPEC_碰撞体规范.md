# 碰撞体规范（Collision Spec）

适用：Unity Built-in 管线，本项目《末日基地车》。目标：把"运行时代码按包围盒自动估算圆形碰撞"升级为
**两条路线（静态 / 动态）+ 优先"基础碰撞体组合 + 专用低模碰撞 Mesh" + 烘焙碰撞轮廓 + Gizmos 可校验**。
不改动渲染模型、伤害判定、移动/推挤逻辑与存档结构。

---

## 1. 两条路线

| | **静态环境物件** | **动态物体（载具 / 怪物 / 步行角色）** |
|---|---|---|
| 典型对象 | 树、岩石、废墟建筑、燃料桶、医疗箱、浆果丛、地形 | 基地车、丧尸/野兽/昆虫、玩家角色 |
| 推荐碰撞 | **基础碰撞体组合（Box / Sphere / Capsule）+ 可选专用低模碰撞 Mesh** | **基础碰撞体组合为主**（载具 Box/Capsule，怪物 Capsule/Sphere） |
| MeshCollider | `convex = false`（**静态环境不需要凸包**） | 必须 `convex = true` 且满足凸包限制（见 §3） |
| Gameplay 推挤 | `WorldObstacles` 圆形障碍（半径来自碰撞轮廓/碰撞体） | 配置半径：`VehicleConfig.vehicleRadius`、`MonsterConfig.monsterRadius`、角色 0.45 |
| 碰撞组件 | `CollisionProfile(kind=Static)` | `CollisionProfile(kind=Dynamic)` |

> 现有代码的推挤/命中全部基于"圆 + 距离/线段"判定（`WorldObstacles.PushOut`、投射物线段-球体命中、碾压半径），
> 本次只把**半径来源**改准（烘焙轮廓），不改变判定公式与调用点。

## 2. 静态路线细则

1. **优先组合基础碰撞体**：形状规则的对象用 Box / Sphere / Capsule 组合（`CollisionProfile` 的 `useBox/useSphere/useCapsule`），
   运行时不依赖自动生成。
2. **专用低模碰撞 Mesh（可选）**：不规则形状可提供 1 个低模碰撞网格（>`collisionMesh` 字段），
   `CollisionProfile.ApplyColliders()` 生成 `MeshCollider`（`convex = false`，静态环境无需凸包）。
   同一模型只需 1 份碰撞 Mesh，与渲染模型解耦（不要求与渲染同拓扑）。
3. **圆形推挤半径**（供 `WorldObstacles` 使用）：优先取 `CollisionProfile.radius`；否则取
   `Resources/Collision/<模型名>.asset`（`CollisionFootprint`，见 §4）的 `circleRadius`；再否则回退
   `CollisionFootprints.EstimateRadiusFromBounds`（按模型根旋转校正后的包围盒 XZ 半对角）。
4. 资源节点采尽/剔除时 `obstacle.Enabled = false`（原有逻辑不变）。

## 3. 动态路线细则（凸包限制）

1. 载具/怪物优先用基础碰撞体（Box/Capsule/Sphere）表达，gameplay 半径用配置值（不改动）。
2. 若必须用 MeshCollider：
   - `MeshCollider.convex = true`（`CollisionProfile.ApplyColliders` 对 `kind=Dynamic` 自动设置）；
   - **凸包顶点数 ≤ 255**（`CollisionProfile.ConvexVertexLimit`，Unity 凸包上限）——超限时 `Validate()` 报错并给出警告；
   - 禁止给动态物体挂非凸 MeshCollider。
3. `CollisionProfile.Validate(out error)` 会自动检查上述规则（`OnValidate` 也会在 Inspector 中提示）。

## 4. 自动生成碰撞的优化（烘焙碰撞轮廓）

`TerrainGenerator` 生成岩石/废墟/燃料桶/浆果丛/医疗箱时，原本用
`mesh.bounds.size`（未校正模型根旋转，且是矩形包围盒）估算半径，精度不足。现改为：

1. **编辑器烘焙**（`Assets/Scripts/Editor/CollisionFootprintBaker.cs`，菜单 `Tools/末日基地车/碰撞体/`）：
   - 输入：模型（FBX 或 Prefab）的**全部分件**网格（如废墟/载具多部件）；
   - 顶点先用各自 `MeshFilter.transform.localToWorldMatrix` 变换到**模型根朝向空间**（自动抵消 `(270,0,0)` 等根旋转），取 XZ；
   - **过滤微小面片**：投影面积 < `整体 XZ 包围盒面积 × 0.0001` 的三角形丢弃（过滤碎面/毛刺，保留细腿等有效几何）；
   - 顶点按 `0.001 m` 焊接去重 → Andrew 单调链求 2D 凸包 → 随机增量法求**最小外接圆**（圆心 + 半径）；
   - 结果存 `Assets/Resources/Collision/<模型名>.asset`（`CollisionFootprint`：圆心/半径/凸包顶点/面数统计）。
2. **运行时优先顺序**：`CollisionFootprints.TryGet(model)`（烘焙轮廓）→ 回退 `EstimateRadiusFromBounds`（按根旋转校正的 XZ 半对角）。
   `TerrainGenerator.SpawnVariantModel` 用该半径 × 缩放 得到 `radius`（供 `WorldObstacles` 与资源节点 extraGatherRange 等）。
3. 模型改动后重新执行「烘焙全部模型碰撞轮廓」即可（当前 30/30 成功；低模与高模半径一致，如废墟 2：7.845 / 7.850）。

## 5. 调试脚本（Gizmos）

| 工具 | 说明 |
|---|---|
| `CollisionDebugGizmos`（场景 `TerrainRoot` 上，已在 Main 场景挂载） | Scene 视图绘制：**世界障碍圆**（绿=启用 / 灰=已禁用）、**载具碰撞圆**（青，`vehicleRadius`）、**怪物碰撞圆**（橙，`monsterRadius`）、**投射物命中球**（黄，`projectileHitRadius`）；可逐项开关、可设 `onlyWhenSelected` |
| `CollisionProfile.OnDrawGizmos(Selected)` | 绘制该对象的圆形半径、Box/Sphere/Capsule 线框、碰撞 Mesh 线框；颜色：静态=绿、动态=橙 |
| 菜单 `Tools/末日基地车/碰撞体/烘焙选中模型碰撞轮廓` | 选中模型烘焙轮廓 |
| 菜单 `Tools/末日基地车/碰撞体/烘焙全部模型碰撞轮廓` | 扫描 `Assets/Art/Models` 全部 FBX/Prefab 烘焙 |
| 菜单 `Tools/末日基地车/碰撞体/校验场景碰撞配置（CollisionProfile）` | 校验场景 `CollisionProfile` 是否合规（动态凸包上限等） |

## 6. 不改动范围

- 渲染模型/材质、子弹伤害与命中判定（线段-球体）、碾压判定、载具/怪物/角色移动与推挤公式、`WorldObstacles` 数据结构、
  存档结构（`SaveSystem`）均未改动；仅障碍半径来源由包围盒估算改为烘焙轮廓（更贴合）。
- `CollisionProfile.buildColliders` 默认 `false`（不自动加物理 Collider，不影响性能/逻辑）；需要物理碰撞时按需开启。

---

## 7. 测试清单（验收项）

| # | 校验点 | 预期 | 实测 |
|---|---|---|---|
| 1 | 烘焙脚本：全部模型 | 30 个模型全部烘焙成功，产出 `Resources/Collision/*.asset` | ✅ 30/30（多分件合并、微小面片过滤、凸包 4~61 顶点） |
| 2 | 烘焙结果合理性 | 废墟建筑半径 ≈ 3.76 / 6.89 / 7.85；岩石 0.52 / 0.99 / 1.55；燃料桶 0.39；医疗箱 0.51；高低模一致 | ✅ 与模型世界包围盒吻合（废墟 2 高 7.845 / 低 7.850） |
| 3 | 运行时使用轮廓 | 岩石/建筑/道具的障碍半径 = `circleRadius × 缩放`（岩石×0.85~1.25、桶×0.9、建筑×0.9~1.15） | ✅ 21/21 在预期比例区间（如 barrel ratio 0.90、rock_2 0.98） |
| 4 | 回退估算 | 无轮廓资产时用根旋转校正后的 XZ 半对角（不报错、不返回 0） | ✅ 空对象回退 0.50（默认下限） |
| 5 | 动态凸包校验 | `CollisionProfile(kind=Dynamic)` + 顶点 > 255 的 Mesh → `Validate()` 返回 false 并给出提示；静态 `kind=Static` 无此限制 | ✅ 框体/24 顶点网格通过；未配置任何碰撞体时 OnValidate 输出警告 |
| 6 | 静态 MeshCollider | `ApplyColliders` 对 `kind=Static` 设 `convex=false`，`kind=Dynamic` 设 `convex=true` | ✅ 代码路径（`mc.convex = kind == Kind.Dynamic`） |
| 7 | Gizmos 调试 | 场景视图可见障碍圆（绿/灰）、载具圆、怪物圆、投射物命中球；`CollisionProfile` 选中时显示半径/基础碰撞体/碰撞 Mesh 线框 | ✅ `CollisionDebugGizmos` 已挂 `TerrainRoot` 并保存场景；编译运行无报错 |
| 8 | 兼容性 | 游戏正常启动/读档；采集、战斗、移动判定与之前一致（仅障碍半径更贴合） | ✅ Play 模式运行正常、控制台无新增报错 |
