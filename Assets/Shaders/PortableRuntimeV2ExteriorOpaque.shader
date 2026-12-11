// Project:         Daggerfall Unity Portable Runtime V2
// Stage:           D-R4A production ordinary-opaque candidate
//
// This shader is intentionally limited to the source-proven Full30
// ordinary-opaque contract. It is not a drop-in replacement for the stock
// shader's optional normal, emission, parallax, metallic, alpha, window, or
// custom-replacement paths. Those paths remain legacy-authoritative.
Shader "PortableRuntimeV2/ExteriorOpaque"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _SpecColor("Spec color", Color) = (0.5,0.5,0.5,0.5)
        _MainTex("Albedo Map", 2D) = "white" {}
        [HideInInspector] _UseAtlasAddressing("Use H1 atlas addressing metadata", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 200

        Cull Back
        ZWrite On
        ZTest LEqual
        Blend Off
        ColorMask RGBA

        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf BlinnPhong vertex:vert

        half4 _Color;
        sampler2D _MainTex;
        float _UseAtlasAddressing;

        struct Input
        {
            float2 uv_MainTex;
            float4 atlasRect : TEXCOORD1;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.atlasRect = v.texcoord1;
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            half4 albedo;
            if (_UseAtlasAddressing > 0.5 &&
                abs(IN.atlasRect.z) > 0.0 && IN.atlasRect.w > 0.0)
            {
                float2 rawUV = IN.uv_MainTex;
                float2 rectSize = abs(IN.atlasRect.zw);
                float2 localUV = rawUV - floor(rawUV);
                if (IN.atlasRect.z >= 0.0)
                    localUV = saturate(rawUV);
                float2 sampleUV = IN.atlasRect.xy + localUV * rectSize;
                float2 rawDx = ddx(rawUV);
                float2 rawDy = ddy(rawUV);
                albedo = tex2Dgrad(
                    _MainTex,
                    sampleUV,
                    rawDx * rectSize,
                    rawDy * rectSize) * _Color;
            }
            else
            {
                albedo = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            }
            o.Albedo = albedo.rgb;
            o.Alpha = albedo.a;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
