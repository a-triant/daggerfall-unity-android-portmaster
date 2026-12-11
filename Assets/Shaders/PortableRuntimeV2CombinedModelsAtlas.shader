Shader "Portable Runtime V2/RK3326/CombinedModels Array"
{
    Properties
    {
        _AtlasArray ("Ordinary Opaque Source-Mip Array", 2DArray) = "" {}
        _ArraySize ("Padded Array Dimensions", Vector) = (1, 1, 0, 0)
        _AtlasMipCount ("Array Mip Count", Float) = 1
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
            #pragma target 3.5
            #pragma require 2darray
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ VERTEXLIGHT_ON
            #pragma multi_compile_fog

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            // This shader evaluates the moving player Torch per fragment. Keep
            // it out of the interpolated vertex-light sum to avoid double counting.
            #define PORTABLE_RUNTIME_V2_PLAYER_TORCH_FRAGMENT 1
            #include "PortableRuntimeV2ExteriorCityPointLights.cginc"

            UNITY_DECLARE_TEX2DARRAY(_AtlasArray);
            float4 _ArraySize;
            float _AtlasMipCount;

            half3 PortableRuntimeV2ShadePlayerTorchPointLight(float3 worldPosition, half3 worldNormal)
            {
                if (_PortableRuntimeV2PlayerTorchCount <= 0)
                    return 0.0h;

                float4 positionAndRange = _PortableRuntimeV2PlayerTorchPositionRange;
                if (positionAndRange.w <= 0.0)
                    return 0.0h;

                float3 toLight = positionAndRange.xyz - worldPosition;
                float distanceSquared = max(dot(toLight, toLight), 0.000001);
                float spatialRangeSquared = positionAndRange.w * positionAndRange.w;
                if (distanceSquared >= spatialRangeSquared)
                    return 0.0h;

                half diffuse = max(dot(worldNormal, toLight * rsqrt(distanceSquared)), 0.0h);
                float attenuationRange = _PortableRuntimeV2PlayerTorchColor.a;
                float attenuationRangeSquared = max(attenuationRange * attenuationRange, 0.000001);
                half attenuation = rcp(1.0 + distanceSquared * (25.0 / attenuationRangeSquared));
                // Preserve the full near-field Torch response, then ease it to
                // zero over the outer 18% of its spatial range. The cutoff
                // remains bounded, but the wall no longer gets a hard-edged
                // circle as fragments cross the range boundary.
                float normalizedDistanceSquared = distanceSquared / spatialRangeSquared;
                half rangeFade = 1.0h - smoothstep(0.82 * 0.82, 1.0, normalizedDistanceSquared);
                return max(_PortableRuntimeV2PlayerTorchColor.rgb, 0.0h) * diffuse * attenuation * rangeFade;
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 arrayData : TEXCOORD1;
                float4 wrapMode : TEXCOORD2;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 rawUV : TEXCOORD0;
                float4 arrayData : TEXCOORD1;
                float4 wrapMode : TEXCOORD2;
                half3 lighting : TEXCOORD3;
                UNITY_FOG_COORDS(4)
                float3 worldPosition : TEXCOORD5;
                half3 worldNormal : TEXCOORD6;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.rawUV = v.uv;
                o.arrayData = v.arrayData;
                o.wrapMode = v.wrapMode;

                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPosition = worldPosition;
                o.worldNormal = worldNormal;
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
                // Compute gradients before Repeat wrapping, then scale them into
                // array UV space. The texture dimensions recover the native source
                // texel footprint, so the backend selects mip levels like the stock
                // implicit sampler without a discontinuity at the Repeat seam.
                float2 arrayDx = ddx(i.rawUV) * i.arrayData.xy;
                float2 arrayDy = ddy(i.rawUV) * i.arrayData.xy;

                float2 localUV;
                localUV.x = i.wrapMode.x > 0.5 ? frac(i.rawUV.x) : saturate(i.rawUV.x);
                localUV.y = i.wrapMode.y > 0.5 ? frac(i.rawUV.y) : saturate(i.rawUV.y);
                float2 sampleUV = localUV * i.arrayData.xy;
                fixed4 albedo = _AtlasArray.SampleGrad(
                    sampler_AtlasArray,
                    float3(sampleUV, i.arrayData.z),
                    arrayDx,
                    arrayDy);
                half3 torchLighting = PortableRuntimeV2ShadePlayerTorchPointLight(
                    i.worldPosition,
                    normalize(i.worldNormal));
                fixed4 result = fixed4(albedo.rgb * (i.lighting + torchLighting), albedo.a);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
    Fallback Off
}
