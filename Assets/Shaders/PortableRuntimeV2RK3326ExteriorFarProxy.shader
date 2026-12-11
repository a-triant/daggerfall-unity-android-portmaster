// Project:         Daggerfall Unity Portable Runtime V2
// Target:          RK3326-class Android ARM64 devices using GLES3
// Purpose:         One-pass opaque vertex-color shader for exact-triangle FAR proxies
Shader "Portable Runtime V2/RK3326/ExteriorFarProxy"
{
    Properties
    {
        _Color("Global Color", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 50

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
            #pragma multi_compile_fog

            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR0;
                half3 lighting : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);

                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 worldNormal = UnityObjectToWorldNormal(v.normal);
                half3 ambient = max(ShadeSH9(half4(worldNormal, 1.0h)), 0.0h);
                float3 toLight = _WorldSpaceLightPos0.xyz -
                    worldPosition * _WorldSpaceLightPos0.w;
                half3 lightDirection = normalize(toLight);
                half diffuse = saturate(dot(worldNormal, lightDirection));

                o.color = fixed4(v.color.rgb * _Color.rgb, 1.0h);
                // FAR vertex alpha is never an emission marker. Window and
                // emissive source slots are represented with opaque albedo
                // colors so this pass stays uniformly lit and low cost.
                o.lighting = max(ambient + _LightColor0.rgb * diffuse, 0.0h);
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 result = fixed4(i.color.rgb * i.lighting, 1.0h);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
}
