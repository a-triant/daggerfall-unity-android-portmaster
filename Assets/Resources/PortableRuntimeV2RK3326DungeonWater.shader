Shader "Portable Runtime V2/RK3326/DungeonWater"
{
    Properties
    {
        _Color ("Water Tint", Color) = (0.172,0.463,0.435,1)
        _Transparency ("Transparency", Range(0.0, 1.0)) = 0.6
        [Toggle(_NORMALMAP)] _UseNormalMap ("Use Normal Waves", Float) = 0
        [Normal] _BumpMap ("Wave Normal Map", 2D) = "bump" {}
        _WaveScale ("Wave Scale", Float) = 0.07
        _WaveSpeed ("Wave Speed (X, Y)", Vector) = (19,9,-16,-7)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile_fog

            #include "UnityCG.cginc"

            fixed4 _Color;
            half _Transparency;
            sampler2D _BumpMap;
            float _WaveScale;
            float4 _WaveSpeed;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 waveUV : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.waveUV = (worldPos.xz + _WaveSpeed.xy * _Time.y) * _WaveScale;
                UNITY_TRANSFER_FOG(o, o.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half3 tint = _Color.rgb;
                #if defined(_NORMALMAP)
                    // One optional normal read adds a restrained moving wave tint.
                    half3 waveNormal = UnpackNormal(tex2D(_BumpMap, i.waveUV));
                    tint *= 0.85h + 0.15h * waveNormal.z;
                #endif

                // The stock basic water shader uses its transparency control
                // directly; horizon tint alpha is not an opacity multiplier.
                fixed4 water = fixed4(tint, _Transparency);
                UNITY_APPLY_FOG(i.fogCoord, water);
                return water;
            }
            ENDCG
        }
    }

    FallBack Off
}
