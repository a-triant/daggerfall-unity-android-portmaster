// Project:         Daggerfall Unity Portable Runtime V2
// Target:          RK3326-class Android ARM64 devices using GLES3
// Purpose:         Low-cost H1 atlas/native opaque material with stock UV0 + H1 UV1 addressing
Shader "Portable Runtime V2/RK3326/ExteriorH1Opaque"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        // Retained for the shared H1 material contract. This ForwardBase shader
        // intentionally has no per-pixel specular or normal-map path.
        _SpecColor("Spec color", Color) = (0.5,0.5,0.5,0.5)
        _MainTex("Albedo Map", 2D) = "white" {}
        [HideInInspector] _UseAtlasAddressing("Use H1 atlas addressing metadata", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode" = "ForwardBase" }

            Cull Back
            ZWrite On
            ZTest LEqual
            Blend Off

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ VERTEXLIGHT_ON
            #pragma multi_compile_fog

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "PortableRuntimeV2ExteriorCityPointLights.cginc"

            fixed4 _Color;
            sampler2D _MainTex;
            float _UseAtlasAddressing;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 atlasRect : TEXCOORD1;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 atlasRect : TEXCOORD1;
                half3 lighting : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.atlasRect = v.atlasRect;

                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 worldNormal = UnityObjectToWorldNormal(v.normal);
                half3 lighting = max(ShadeSH9(half4(worldNormal, 1.0h)), 0.0h);

                float3 toLight = _WorldSpaceLightPos0.xyz -
                    worldPosition * _WorldSpaceLightPos0.w;
                half3 lightDirection = normalize(toLight);
                half diffuse = saturate(dot(worldNormal, lightDirection));
                lighting += _LightColor0.rgb * diffuse;

                lighting += PortableRuntimeV2ShadeExteriorCityPointLights(worldPosition, worldNormal);

                o.lighting = max(lighting, 0.0h);
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo;
                if (_UseAtlasAddressing > 0.5 &&
                    abs(i.atlasRect.z) > 0.0 && i.atlasRect.w > 0.0)
                {
                    float2 rawUV = i.uv;
                    float2 rectSize = abs(i.atlasRect.zw);
                    float2 localUV = rawUV - floor(rawUV);
                    if (i.atlasRect.z >= 0.0)
                        localUV = saturate(rawUV);

                    float2 sampleUV = i.atlasRect.xy + localUV * rectSize;
                    albedo = tex2Dgrad(
                        _MainTex,
                        sampleUV,
                        ddx(rawUV) * rectSize,
                        ddy(rawUV) * rectSize) * _Color;
                }
                else
                {
                    // Native bindings without UV1 metadata use their direct UV0
                    // and the native texture's own wrap mode.
                    albedo = tex2D(_MainTex, i.uv) * _Color;
                }

                fixed4 result = fixed4(albedo.rgb * i.lighting, albedo.a);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
}
