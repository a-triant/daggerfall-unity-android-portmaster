Shader "Hidden/PortableRuntimeV2/StageDR2BFixedRectProof"
{
    Properties
    {
        _SourceTex ("Standalone Source", 2D) = "white" {}
        _AtlasTex ("Proof Page", 2D) = "white" {}
        _Rect ("Fixed Normalized Rect", Vector) = (0, 0, 1, 1)
        _RawScale ("Raw UV Scale", Vector) = (1, 1, 0, 0)
        _RawOffset ("Raw UV Offset", Vector) = (0, 0, 0, 0)
        _Lod ("Explicit Proof LOD", Float) = 0
        [HideInInspector] _UseCandidate ("Use Candidate", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Name "StageDR2BFixedRectProof"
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

            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 rawUV = input.uv * _RawScale.xy + _RawOffset.xy;
                float2 repeatUV = rawUV - floor(rawUV);
                if (_UseCandidate > 0.5)
                {
                    float2 atlasUV = _Rect.xy + repeatUV * _Rect.zw;
                    return tex2Dlod(_AtlasTex, float4(atlasUV, 0.0, _Lod));
                }
                return tex2Dlod(_SourceTex, float4(repeatUV, 0.0, _Lod));
            }
            ENDCG
        }
    }
}
