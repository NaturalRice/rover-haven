// 《末日基地车》通用 PBR Shader（内置渲染管线 / Surface Shader，等效 Standard 光照）
//
// 输入固定 3 张贴图（SeparateUV 分部件资产，三张图共用同一套 UV）：
//   _BaseMap : BaseColor 固有色，sRGB
//   _BumpMap : Normal 法线，导入器设为 NormalMap 类型（非 sRGB）
//   _RMMap   : 合并图，非 sRGB。实测通道语义为 glTF/Tripo 的 ORM 打包：
//              R = Occlusion 环境光遮蔽
//              G = Roughness 粗糙度
//              B = Metallic  金属度
//
// 内部逻辑：
//   Occlusion  = ORM.R
//   Smoothness = 1 - ORM.G
//   Metallic   = ORM.B * _MetallicScale
//   Normal     = UnpackScaleNormal(NormalMap, _BumpScale)
//   Albedo     = BaseColor * _Tint
//
// 属性名沿用 _RMMap（项目历史命名，材质引用保持不变），语义以上表为准。
// 高模 / 低模共用本 Shader；贴图 2k / 4k 均可，无需修改 Shader。
Shader "RoverHaven/PBR_RM"
{
    Properties
    {
        _Tint ("Albedo Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("BaseColor (sRGB)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1.0
        _RMMap ("ORM (R=AO, G=Roughness, B=Metallic)", 2D) = "white" {}
        _MetallicScale ("Metallic Scale (0 for wood/leaves/cloth)", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma multi_compile_instancing
        #pragma target 3.0

        #include "UnityStandardUtils.cginc"

        sampler2D _BaseMap;
        sampler2D _BumpMap;
        sampler2D _RMMap;
        fixed4 _Tint;
        half _BumpScale;
        half _MetallicScale;

        struct Input
        {
            float2 uv_BaseMap;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 baseColor = tex2D(_BaseMap, IN.uv_BaseMap) * _Tint;
            o.Albedo = baseColor.rgb;
            o.Alpha = baseColor.a;

            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BaseMap), _BumpScale);

            // ORM 拆通道：R → 遮蔽；G → 1-G → 光滑度；B → 金属度（可整体缩放修正）
            fixed3 orm = tex2D(_RMMap, IN.uv_BaseMap).rgb;
            o.Occlusion = orm.r;
            o.Smoothness = 1.0 - orm.g;
            o.Metallic = orm.b * _MetallicScale;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
