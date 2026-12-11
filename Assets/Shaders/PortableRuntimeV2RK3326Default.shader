// Project:         Daggerfall Unity Portable Runtime V2
// Target:          RK3326-class Android ARM64 devices using GLES3
// Purpose:         Lightweight ordinary-opaque replacement for Daggerfall/Default
Shader "Portable Runtime V2/RK3326/Default"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Albedo Map", 2D) = "white" {}
        [HideInInspector] _BumpMap("Unused Normal Map", 2D) = "bump" {}
        _EmissionMap("Emission Map", 2D) = "white" {}
        _EmissionColor("Emission Color", Color) = (0,0,0,1)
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
            #pragma multi_compile_local __ _EMISSION

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "PortableRuntimeV2ExteriorCityPointLights.cginc"

            fixed4 _Color;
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
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);

                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 worldNormal = UnityObjectToWorldNormal(v.normal);

                // SH ambient keeps unlit interior surfaces readable. The base
                // light is evaluated at vertices to keep this pass inexpensive.
                half3 lighting = max(ShadeSH9(half4(worldNormal, 1.0h)), 0.0h);
                float3 toLight = _WorldSpaceLightPos0.xyz -
                    worldPosition * _WorldSpaceLightPos0.w;
                half3 lightDirection = normalize(toLight);
                half diffuse = saturate(dot(worldNormal, lightDirection));
                lighting += _LightColor0.rgb * diffuse;

                // Preserve other local vertex lights while taking selected
                // exterior city lights from the bounded selector payload.
                lighting += PortableRuntimeV2ShadeExteriorCityPointLights(worldPosition, worldNormal);

                o.lighting = max(lighting, 0.0h);
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv) * _Color;
                fixed3 color = albedo.rgb * i.lighting;

                #if defined(_EMISSION)
                    color += tex2D(_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                #endif

                fixed4 result = fixed4(color, albedo.a);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
}
