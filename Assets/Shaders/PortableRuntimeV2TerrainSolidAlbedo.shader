// Project:         Daggerfall Unity Portable Runtime V2
// Diagnostic:      Terrain solid-albedo material isolation
//
// Development-only diagnostic shader. It intentionally keeps the Unity
// Terrain material-template contract used by the stock Daggerfall terrain
// shader, but does not sample any terrain tilemap, atlas, texture array,
// normal, parallax, or metallic/gloss texture.
Shader "Portable Runtime V2/Diagnostics/TerrainSolidAlbedo"
{
    Properties
    {
        _Color("Diagnostic Solid Albedo", Color) = (0.5,0.5,0.5,1)

        // Unity Terrain initializes these conventional properties when a
        // materialTemplate is assigned. They are retained for compatibility,
        // but are deliberately unused by the diagnostic pass.
        [HideInInspector] _MainTex("BaseMap (RGB)", 2D) = "white" {}
        [HideInInspector] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _SplatTex3("Layer 3 (A)", 2D) = "white" {}
        [HideInInspector] _SplatTex2("Layer 2 (B)", 2D) = "white" {}
        [HideInInspector] _SplatTex1("Layer 1 (G)", 2D) = "white" {}
        [HideInInspector] _SplatTex0("Layer 0 (R)", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Cull Back
        ZWrite On
        ZTest LEqual
        Blend Off
        ColorMask RGBA

        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Lambert

        fixed4 _Color;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = _Color.rgb;
            o.Alpha = 1.0;
        }
        ENDCG
    }

    FallBack Off
}
