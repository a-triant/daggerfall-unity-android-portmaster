Shader "Portable Runtime V2/RK3326/Billboard"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _MainTex ("Albedo Map", 2D) = "white" {}
        _EmissionMap ("Emission Map", 2D) = "white" {}
        _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _UpVector ("Up Vector (XYZ)", Vector) = (0,1,0,0)
    }

    SubShader
    {
        Tags
        {
                "IgnoreProjector" = "True"
                "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }
        Cull Off
        ZWrite On

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile __ VERTEXLIGHT_ON
            #pragma multi_compile_fog
            #pragma shader_feature_local __ _EMISSION
            #pragma shader_feature_local __ PORTABLE_RUNTIME_V2_NATURE_TORCH_PER_FRAGMENT
            #pragma shader_feature_local __ PORTABLE_RUNTIME_V2_BILLBOARD_NO_LAMP

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
#if defined(PORTABLE_RUNTIME_V2_NATURE_TORCH_PER_FRAGMENT)
            #define PORTABLE_RUNTIME_V2_PLAYER_TORCH_FRAGMENT 1
#endif
            #include "PortableRuntimeV2ExteriorCityPointLights.cginc"
            #include "AutoLight.cginc"

            fixed4 _Color;
            half _Cutoff;
            sampler2D _MainTex;
            sampler2D _EmissionMap;
            fixed4 _EmissionColor;
            float3 _UpVector;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 tangent : TANGENT;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPosition : TEXCOORD1;
                half3 worldNormal : TEXCOORD2;
                half3 indirectLighting : TEXCOORD3;
                LIGHTING_COORDS(4, 5)
                UNITY_FOG_COORDS(6)
            };

            v2f vert(appdata v)
            {
                v2f o;

                // Keep Daggerfall billboard-batch layout: tangent.xy stores size,
                // tangent.zw stores the corner, and the quad rotates toward camera.
                float3 viewDirection = UNITY_MATRIX_V._m02_m12_m22;
                float3 rightVector = normalize(cross(viewDirection, _UpVector));
                v.vertex.xyz += rightVector * (v.tangent.z - 0.5) * v.tangent.x;
                v.vertex.xyz += _UpVector * (v.tangent.w - 0.5) * v.tangent.y;

                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                // Match NormalsJob and the stock billboard shader's view-space
                // normal rotation while keeping the RK3326 mesh free of a
                // NORMAL vertex stream.
                float3 stockBillboardNormal = float3(0.0, 0.70710678, 0.70710678);
                float3 viewBillboardNormal = mul((float3x3)UNITY_MATRIX_V, stockBillboardNormal);
                half3 worldNormal = UnityObjectToWorldNormal(viewBillboardNormal);
                half3 indirectLighting = max(ShadeSH9(half4(worldNormal, 1.0h)), 0.0h);

                // Nature-only lab variant: compiles the city-lamp payload loop out
                // of this batch. SH9, the ForwardBase main light and the torch
                // path stay unchanged.
                #if !defined(PORTABLE_RUNTIME_V2_BILLBOARD_NO_LAMP)
                indirectLighting += PortableRuntimeV2ShadeExteriorCityPointLights(worldPosition, worldNormal);
                #endif

                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.worldPosition = worldPosition;
                o.worldNormal = worldNormal;
                o.indirectLighting = max(indirectLighting, 0.0h);
                TRANSFER_VERTEX_TO_FRAGMENT(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv) * _Color;
                clip(albedo.a - _Cutoff);

                UNITY_LIGHT_ATTENUATION(mainLightAttenuation, i, i.worldPosition);
                float3 toLight = _WorldSpaceLightPos0.xyz -
                    i.worldPosition * _WorldSpaceLightPos0.w;
                half3 lighting = i.indirectLighting + _LightColor0.rgb * mainLightAttenuation *
                    saturate(dot(i.worldNormal, normalize(toLight)));

                #if defined(PORTABLE_RUNTIME_V2_NATURE_TORCH_PER_FRAGMENT)
                    lighting += PortableRuntimeV2ShadePlayerTorchPerFragment(
                        i.worldPosition, normalize(i.worldNormal));
                #endif

                fixed3 color = albedo.rgb * lighting;

                #if defined(_EMISSION)
                    half3 emission = tex2D(_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                    color = (albedo.rgb - emission) * lighting + emission;
                #endif

                fixed4 result = fixed4(color, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }

    FallBack Off
}
