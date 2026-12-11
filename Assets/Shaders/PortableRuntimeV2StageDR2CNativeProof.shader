Shader "Hidden/PortableRuntimeV2/StageDR2CNativeProof"
{
    Properties
    {
        _ReferenceTex ("Standalone Source", 2D) = "white" {}
        _CandidateTex ("Native NPOT Candidate", 2D) = "white" {}
        _RawScale ("Raw UV Scale", Vector) = (1, 1, 0, 0)
        _RawOffset ("Raw UV Offset", Vector) = (0, 0, 0, 0)
        _Lod ("Explicit Proof LOD", Float) = 0
        [HideInInspector] _UseCandidate ("Use Candidate", Float) = 0
        [HideInInspector] _UseExplicitLod ("Use Explicit LOD", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Name "StageDR2CNativeProof"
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

            sampler2D _ReferenceTex;
            sampler2D _CandidateTex;
            float4 _RawScale;
            float4 _RawOffset;
            float _Lod;
            float _UseCandidate;
            float _UseExplicitLod;

            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 rawUV = input.uv * _RawScale.xy + _RawOffset.xy;
                if (_UseCandidate > 0.5)
                {
                    if (_UseExplicitLod > 0.5)
                        return tex2Dlod(_CandidateTex, float4(rawUV, 0.0, _Lod));
                    return tex2D(_CandidateTex, rawUV);
                }
                if (_UseExplicitLod > 0.5)
                    return tex2Dlod(_ReferenceTex, float4(rawUV, 0.0, _Lod));
                return tex2D(_ReferenceTex, rawUV);
            }
            ENDCG
        }
    }
}
