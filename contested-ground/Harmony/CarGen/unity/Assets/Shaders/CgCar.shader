// Opaque shader for the mod's cars. One bake per body wears a different way on every car:
//
//   _MainTex  what shows where there is no paint: trim, rubber, the interior, and under the paint
//             (rust, primer, bare steel)
//   _RMOM     roughness, metallic, occlusion; alpha = where the body is painted
//   _Wear     r = where paint goes first, g = where grime sits, b = where dust settles;
//             alpha = lamp parts that light up (1 a headlamp, 0.5 a tail lamp)
//   _Livery   an atlas of side graphics; uv2 runs 0..1 across the panel one is laid on (front to
//             back on the driver's side, back to front on the other, so it reads the same way)
//
// and per car (the mod sets these in a property block from the car's look, CarLook.cs): the paint
// (_Color), a second paint for the panels in _OddPanels (a bit per panel; the panel number is the
// vertex colour's red), how far gone the paint is (_Rust), grime (_Dirt), dust (_Dust), how
// glossy the paint still is (_Gloss), how sun-faded (_Fade), which livery (_LiveryCell), which
// windows are broken (_Broken, a bit per window: the distant body's glass is opaque and carries
// its window number in the vertex colour's blue, so a broken one can go dark like an opening) and
// whether the lamps are on (_LightsOn). _MacroAO is the light level the game feeds block models
// and entities (see CgProp.shader).
Shader "ContestedGround/Car"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        [NoScaleOffset] [Normal] _Normal ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _RMOM ("Roughness, metallic, occlusion, paint", 2D) = "white" {}
        [NoScaleOffset] _Wear ("Wear, grime, dust, glow", 2D) = "black" {}
        [NoScaleOffset] _Livery ("Liveries", 2D) = "black" {}
        _Color ("Paint", Color) = (0.6, 0.6, 0.6, 1)
        _Color2 ("Paint of the odd panels", Color) = (0.4, 0.4, 0.4, 1)
        _OddPanels ("Odd panels (a bit each)", Float) = 0
        _Rust ("Paint gone", Range(0, 1)) = 0.3
        _Dirt ("Grime", Range(0, 1)) = 0.4
        _Dust ("Dust", Range(0, 1)) = 0.4
        _Gloss ("Paint gloss", Range(0, 1)) = 0.75
        _Gloss2 ("Gloss of the odd panels", Range(0, 1)) = 0.5
        _Fade ("Sun fade", Range(0, 1)) = 0.2
        _PaintMetal ("Paint flake", Range(0, 1)) = 0.25
        _LiveryGrid ("Livery atlas columns, rows, and each cell's clear margin", Vector) = (4, 4, 0, 0)
        _LiveryCell ("Livery cell (-1 none)", Float) = -1
        _Broken ("Broken windows (a bit each)", Float) = 0
        _LightsOn ("Lamps lit", Range(0, 1)) = 0
        _MacroAO ("Block light", Range(0, 1)) = 1
        _IndoorLight ("Ambient left at block light 0", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300

        CGPROGRAM
        // dithercrossfade: the game makes every block model's LOD group cross-fade, and without it
        // the close and the distant body would both be drawn in full while they swap
        #pragma surface surf Standard fullforwardshadows addshadow nolightmap nodynlightmap nodirlightmap nometa dithercrossfade
        #pragma target 3.5

        sampler2D _MainTex;
        sampler2D _Normal;
        sampler2D _RMOM;
        sampler2D _Wear;
        sampler2D _Livery;
        fixed4 _Color;
        fixed4 _Color2;
        float _OddPanels;
        half _Rust;
        half _Dirt;
        half _Dust;
        half _Gloss;
        half _Gloss2;
        half _Fade;
        half _PaintMetal;
        float4 _LiveryGrid;
        float _LiveryCell;
        float _Broken;
        half _LightsOn;
        half _MacroAO;
        half _IndoorLight;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_Livery;
            fixed4 color : COLOR;
        };

        static const fixed3 DustColor = fixed3(0.36, 0.31, 0.25);
        static const fixed3 GrimeColor = fixed3(0.10, 0.075, 0.05);

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 under = tex2D(_MainTex, IN.uv_MainTex);
            fixed4 rmo = tex2D(_RMOM, IN.uv_MainTex);
            fixed4 wear = tex2D(_Wear, IN.uv_MainTex);

            // the panel's paint
            float panel = floor(IN.color.r * 255.0 + 0.5);
            float odd = step(0.5, panel) * fmod(floor(_OddPanels / exp2(panel - 1.0) + 0.0001), 2.0);
            fixed3 paint = lerp(_Color.rgb, _Color2.rgb, odd);
            half gloss = lerp(_Gloss, _Gloss2, odd);

            // a livery on the sides, over the paint and under the wear
            float2 luv = IN.uv2_Livery;
            float cell = max(_LiveryCell, 0.0);
            float2 at = float2(fmod(cell, _LiveryGrid.x), floor(cell / _LiveryGrid.x));
            float inside = step(0.0, _LiveryCell) * step(0.0, luv.x) * step(luv.x, 1.0) * step(0.0, luv.y) * step(luv.y, 1.0);
            // cells count from the atlas's top left; v runs up from its bottom. The picture sits
            // inside a clear margin, so filtering at its edge never reaches the cell next door
            float2 inner = lerp(_LiveryGrid.z, 1.0 - _LiveryGrid.z, saturate(luv));
            fixed4 livery = tex2D(_Livery, float2(at.x + inner.x, _LiveryGrid.y - 1.0 - at.y + inner.y) / _LiveryGrid.xy);
            paint = lerp(paint, livery.rgb, livery.a * inside * IN.color.g);

            // sun fade where dust would lie: paler and greyer
            half grey = dot(paint, half3(0.3, 0.5, 0.2));
            paint = lerp(paint, lerp(paint, grey * 1.15 + 0.07, 0.65), wear.b * _Fade);

            half bar = lerp(1.02, 0.42, _Rust);
            half gone = smoothstep(bar, bar + 0.06, wear.r);
            half left = rmo.a * (1.0 - gone);
            fixed3 c = lerp(under.rgb, paint, left);
            half rough = lerp(rmo.r, 1.0 - gloss + wear.b * _Fade * 0.4, left);
            // bare metal and chrome at 0.6: fully metallic parts go near black in the game, whose
            // reflections are too dim to light them
            half metal = lerp(rmo.g * (1.0 - rmo.a) * 0.6, _PaintMetal, left);

            half grime = saturate(wear.g * _Dirt * 1.6);
            c = lerp(c, GrimeColor, grime * 0.85);
            rough = lerp(rough, 0.9, grime);
            half dust = saturate(wear.b * _Dust * 1.1);
            c = lerp(c, DustColor, dust * 0.6);
            rough = lerp(rough, 0.95, dust);
            metal *= 1.0 - saturate(grime + dust);

            // the distant body's opaque glass: a broken window is a dark opening, not a pane
            float window = floor(IN.color.b * 255.0 + 0.5);
            float open = step(0.5, window) * fmod(floor(_Broken / exp2(window - 1.0) + 0.0001), 2.0);
            c = lerp(c, fixed3(0.012, 0.011, 0.01), open);
            rough = lerp(rough, 1.0, open);

            o.Albedo = c;
            o.Normal = UnpackNormal(tex2D(_Normal, IN.uv_MainTex));
            o.Smoothness = 1.0 - saturate(rough);
            o.Metallic = metal;
            o.Occlusion = rmo.b * lerp(_IndoorLight, 1, _MacroAO);
            half head = step(0.75, wear.a);
            half tail = step(0.25, wear.a) * (1.0 - head);
            o.Emission = (head * half3(2.2, 2.1, 1.9) + tail * half3(1.4, 0.05, 0.03)) * _LightsOn * (1.0 - dust);
        }
        ENDCG
    }
    FallBack Off
}
