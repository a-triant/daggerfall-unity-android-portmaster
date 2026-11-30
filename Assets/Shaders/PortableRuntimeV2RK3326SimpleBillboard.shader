// Project:         Daggerfall Unity Portable Runtime V2
// Target:          RK3326-class Android ARM64 devices using GLES3
// Purpose:         Low-cost cutout material for standalone billboards and actors.
Shader "Portable Runtime V2/RK3326/SimpleBillboard"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _MainTex("Albedo Map", 2D) = "white" {}
        [HideInInspector] _BumpMap("Unused Normal Map", 2D) = "bump" {}
        _EmissionMap("Emission Map", 2D) = "white" {}
        _EmissionColor("Emission Color", Color) = (0,0,0,1)
    }

    SubShader
    {
        Tags
        {
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }
        LOD 100
        Cull Off
        ZWrite On

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ VERTEXLIGHT_ON
            #pragma multi_compile_fog
            #pragma shader_feature_local __ _EMISSION

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #define PORTABLE_RUNTIME_V2_PLAYER_TORCH_FRAGMENT 1
            #include "PortableRuntimeV2ExteriorCityPointLights.cginc"

            fixed4 _Color;
            half _Cutoff;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _EmissionMap;
            fixed4 _EmissionColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 lighting : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                float3 worldPosition : TEXCOORD3;
                half3 worldNormal : TEXCOORD4;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);

                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPosition = worldPosition;
                o.worldNormal = worldNormal;
                half3 lighting = max(ShadeSH9(half4(worldNormal, 1.0h)), 0.0h);
                float3 toLight = _WorldSpaceLightPos0.xyz -
                    worldPosition * _WorldSpaceLightPos0.w;
                lighting += _LightColor0.rgb * saturate(dot(worldNormal, normalize(toLight)));

                lighting += PortableRuntimeV2ShadeExteriorCityPointLights(worldPosition, worldNormal);

                o.lighting = max(lighting, 0.0h);
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv) * _Color;
                clip(albedo.a - _Cutoff);
                half3 torchLighting = PortableRuntimeV2ShadePlayerTorchPerFragment(
                    i.worldPosition, normalize(i.worldNormal));
                fixed3 color = albedo.rgb * max(i.lighting + torchLighting, 0.0h);

                #if defined(_EMISSION)
                    color += tex2D(_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                #endif

                fixed4 result = fixed4(color, 1.0h);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }

    FallBack Off
}
