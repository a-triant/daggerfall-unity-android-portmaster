Shader "PortableRuntimeV2/OpaqueAtlas"
{
    Properties
    {
        _AtlasTex ("Ordinary Opaque Atlas", 2D) = "white" {}
        _Ambient ("Fixed Ambient", Range(0, 1)) = 0.72
        _Directional ("Fixed Directional", Range(0, 1)) = 0.28
        _Tint ("Albedo Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _UseLocalRepeat ("Use Local Repeat", Float) = 0
        [HideInInspector] _NeutralProof ("Neutral Proof Output", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Name "PortableRuntimeV2Opaque"
            Tags { "LightMode" = "ForwardBase" }
            ZWrite On
            ZTest LEqual
            Cull Back
            Blend Off

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma only_renderers d3d11 gles3

            #include "UnityCG.cginc"

            sampler2D _AtlasTex;
            float4 _Tint;
            float _UseLocalRepeat;
            float _NeutralProof;
            half _Ambient;
            half _Directional;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 atlasRect : TEXCOORD1;
                float4 wrapMode : TEXCOORD2;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 rawUV : TEXCOORD0;
                float4 atlasRect : TEXCOORD1;
                float4 wrapMode : TEXCOORD2;
                half lighting : TEXCOORD3;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.rawUV = input.uv;
                output.atlasRect = input.atlasRect;
                output.wrapMode = input.wrapMode;
                float3 worldNormal = UnityObjectToWorldNormal(input.normal);
                float3 fixedDirection = normalize(float3(0.35, 0.75, 0.25));
                half directional = saturate(dot(worldNormal, fixedDirection));
                output.lighting = saturate(_Ambient + directional * _Directional);
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 rawDx = ddx(input.rawUV);
                float2 rawDy = ddy(input.rawUV);
                float2 sampleUV = input.rawUV;
                float2 sampleDx = rawDx;
                float2 sampleDy = rawDy;

                if (_UseLocalRepeat > 0.5)
                {
                    float2 localUV;
                    if (input.wrapMode.x > 0.5)
                        localUV = input.rawUV - floor(input.rawUV);
                    else
                        localUV = saturate(input.rawUV);

                    sampleUV = input.atlasRect.xy + localUV * input.atlasRect.zw;
                    sampleDx = rawDx * input.atlasRect.zw;
                    sampleDy = rawDy * input.atlasRect.zw;
                }

                fixed4 albedo = tex2Dgrad(_AtlasTex, sampleUV, sampleDx, sampleDy) * _Tint;
                if (_NeutralProof > 0.5)
                    return fixed4(albedo.rgb, 1.0);
                return fixed4(albedo.rgb * input.lighting, 1.0);
            }
            ENDCG
        }
    }
}
