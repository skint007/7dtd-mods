// The prop shader with a glow: the same as ContestedGround/Prop, plus light of its own where the alpha of the
// roughness/metallic/occlusion map says (a lit display, a lamp). It is not dimmed by _MacroAO, so a running
// display still shows in a dark room. Only models whose bake has a glow map use it (ArcadeBundle.cs).
Shader "ContestedGround/PropGlow"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        [NoScaleOffset] [Normal] _Normal ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _RMOM ("Roughness, metallic, occlusion, glow", 2D) = "white" {}
        _MacroAO ("Block light", Range(0, 1)) = 1
        _IndoorLight ("Ambient left at block light 0", Range(0, 1)) = 0.12
        _Glow ("Glow strength", Range(0, 8)) = 0.7
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow nolightmap nodynlightmap nodirlightmap nometa
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _Normal;
        sampler2D _RMOM;
        half _MacroAO;
        half _IndoorLight;
        half _Glow;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 rmo = tex2D(_RMOM, IN.uv_MainTex);
            fixed3 albedo = tex2D(_MainTex, IN.uv_MainTex).rgb;
            o.Albedo = albedo;
            o.Normal = UnpackNormal(tex2D(_Normal, IN.uv_MainTex));
            o.Smoothness = 1 - rmo.r;
            o.Metallic = rmo.g;
            o.Occlusion = rmo.b * lerp(_IndoorLight, 1, _MacroAO);
            o.Emission = albedo * rmo.a * _Glow;
        }
        ENDCG
    }
    FallBack Off
}
