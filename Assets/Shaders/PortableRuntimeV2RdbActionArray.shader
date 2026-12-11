// Scoped per-renderer RDB action-model shader. It mirrors the ordinary opaque RK3326
// ForwardBase lighting/fog path and changes only the albedo lookup to an array.
Shader "Portable Runtime V2/RK3326/RDB Action Array"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTexArray("Albedo Array", 2DArray) = "" {}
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
            #include "PortableRuntimeV2ExteriorCityPointLights.cginc"

            fixed4 _Color;
            UNITY_DECLARE_TEX2DARRAY(_MainTexArray);
            float4 _MainTexArray_ST;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float arraySlice : TEXCOORD1;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float arraySlice : TEXCOORD1;
                half3 lighting : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTexArray);
                o.arraySlice = v.arraySlice;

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
                fixed4 albedo = _MainTexArray.Sample(
                    sampler_MainTexArray, float3(i.uv, i.arraySlice)) * _Color;
                fixed4 result = fixed4(albedo.rgb * i.lighting, albedo.a);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
    Fallback Off
}
