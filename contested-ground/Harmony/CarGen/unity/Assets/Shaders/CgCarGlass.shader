// The cars' glass and lamp lenses: see-through, with the same dust and grime the body gets. The
// vertex colour is the tint and how see-through it is; uv2.x is the window's number, and a window
// whose bit is set in _Broken is left out. Shares the body's _Wear map and its per-car values.
Shader "ContestedGround/CarGlass"
{
    Properties
    {
        [NoScaleOffset] _Wear ("Wear, grime, dust, glow", 2D) = "black" {}
        _Dirt ("Grime", Range(0, 1)) = 0.4
        _Dust ("Dust", Range(0, 1)) = 0.4
        _Broken ("Broken windows (a bit each)", Float) = 0
        _MacroAO ("Block light", Range(0, 1)) = 1
        _IndoorLight ("Ambient left at block light 0", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        LOD 300
        Cull Off
        ZWrite Off

        CGPROGRAM
        // dithercrossfade: see CgCar.shader
        #pragma surface surf Standard alpha:premul nolightmap nodynlightmap nodirlightmap nometa dithercrossfade
        #pragma target 3.5

        sampler2D _Wear;
        half _Dirt;
        half _Dust;
        float _Broken;
        half _MacroAO;
        half _IndoorLight;

        struct Input
        {
            float2 uv_Wear;
            float2 uv2_Wear;
            fixed4 color : COLOR;
        };

        static const fixed3 DustColor = fixed3(0.36, 0.31, 0.25);

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float window = floor(IN.uv2_Wear.x + 0.5);
            float broken = step(0.5, window) * fmod(floor(_Broken / exp2(window - 1.0) + 0.0001), 2.0);
            clip(0.5 - broken);
            fixed4 wear = tex2D(_Wear, IN.uv_Wear);
            half film = saturate(wear.b * _Dust * 0.35 + wear.g * _Dirt * 0.3);
            o.Albedo = lerp(IN.color.rgb, DustColor, film * 0.8);
            o.Alpha = lerp(IN.color.a, 0.92, film);
            o.Smoothness = lerp(0.96, 0.3, film);
            o.Metallic = 0;
            o.Occlusion = lerp(_IndoorLight, 1, _MacroAO);
        }
        ENDCG
    }
    FallBack Off
}
