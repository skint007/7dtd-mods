// Opaque shader for the mod's cars, the prop shader plus paint: the fourth channel of the RMOM map
// says where the body is still painted, and there the colour is multiplied by _Color. The game sets
// _Color on a block model from the block's TintColor (UpdateLight.SetTintColor, which reaches every
// renderer, wheels included: their mask is 0); a driven car's colour is set by the mod. _MacroAO
// is the light level the game feeds block models and entities (see CgProp.shader).
Shader "ContestedGround/Car"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        [NoScaleOffset] [Normal] _Normal ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _RMOM ("Roughness, metallic, occlusion, paint", 2D) = "white" {}
        _Color ("Paint", Color) = (1, 1, 1, 1)
        _PaintGain ("Paint gain over the baked grey", Range(0.5, 2)) = 1.35
        _MacroAO ("Block light", Range(0, 1)) = 1
        _IndoorLight ("Ambient left at block light 0", Range(0, 1)) = 0.12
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
        fixed4 _Color;
        half _PaintGain;
        half _MacroAO;
        half _IndoorLight;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 rmo = tex2D(_RMOM, IN.uv_MainTex);
            fixed3 c = tex2D(_MainTex, IN.uv_MainTex).rgb;
            o.Albedo = lerp(c, saturate(c * _Color.rgb * _PaintGain), rmo.a);
            o.Normal = UnpackNormal(tex2D(_Normal, IN.uv_MainTex));
            o.Smoothness = 1 - rmo.r;
            o.Metallic = rmo.g;
            o.Occlusion = rmo.b * lerp(_IndoorLight, 1, _MacroAO);
        }
        ENDCG
    }
    FallBack Off
}
