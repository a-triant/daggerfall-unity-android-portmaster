Shader "Hidden/PortableRuntimeV2/StageDR2DCompatibleAtlasProof"
{
    Properties
    {
        _SourceTex ("Authoritative Source", 2D) = "white" {}
        _AtlasTex ("Authoritative Atlas Page", 2D) = "white" {}
        _Rect ("Content Rect", Vector) = (0, 0, 1, 1)
        _RawScale ("Raw UV Scale", Vector) = (1, 1, 0, 0)
        _RawOffset ("Raw UV Offset", Vector) = (0, 0, 0, 0)
        _Lod ("Explicit LOD", Float) = 0
        _UseCandidate ("Use Atlas Candidate", Float) = 0
        _UseRepeat ("Use Repeat", Float) = 0
        _UseExplicitLod ("Use Explicit LOD", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Name "StageDR2DCompatibleAtlasProof"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma only_renderers d3d11 gles3

            #include "UnityCG.cginc"

            sampler2D _SourceTex;
            sampler2D _AtlasTex;
            float4 _Rect;
            float4 _RawScale;
            float4 _RawOffset;
            float _Lod;
            float _UseCandidate;
            float _UseRepeat;
            float _UseExplicitLod;

            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 rawUV = input.uv * _RawScale.xy + _RawOffset.xy;
                float2 rawDx = ddx(rawUV);
                float2 rawDy = ddy(rawUV);
                float2 localUV = _UseRepeat > 0.5
                    ? rawUV - floor(rawUV)
                    : saturate(rawUV);
                float2 sampleUV = localUV;
                float2 sampleDx = rawDx;
                float2 sampleDy = rawDy;
                if (_UseCandidate > 0.5)
                {
                    sampleUV = _Rect.xy + localUV * _Rect.zw;
                    sampleDx = rawDx * _Rect.zw;
                    sampleDy = rawDy * _Rect.zw;
                }
                if (_UseExplicitLod > 0.5)
                {
                    return _UseCandidate > 0.5
                        ? tex2Dlod(_AtlasTex, float4(sampleUV, 0.0, _Lod))
                        : tex2Dlod(_SourceTex, float4(sampleUV, 0.0, _Lod));
                }
                return _UseCandidate > 0.5
                    ? tex2Dgrad(_AtlasTex, sampleUV, sampleDx, sampleDy)
                    : tex2Dgrad(_SourceTex, sampleUV, sampleDx, sampleDy);
            }
            ENDCG
        }
    }
}
