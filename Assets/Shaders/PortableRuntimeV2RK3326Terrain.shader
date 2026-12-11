// Project:         Daggerfall Unity Portable Runtime V2
// Purpose:         Low-cost terrain albedo and lighting for GLES3-class GPUs.
//
// Keeps the stock Daggerfall tilemap encoding and texture-array lookup while
// using one forward pass and vertex-computed Lambert/ambient lighting.
Shader "Portable Runtime V2/RK3326/TerrainAlbedo"
{
    Properties
    {
        // Unity Terrain initializes these conventional properties when a
        // materialTemplate is assigned. Terrain albedo is read from _TileTexArr.
        [HideInInspector] _MainTex("BaseMap (RGB)", 2D) = "white" {}
        [HideInInspector] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _SplatTex3("Layer 3 (A)", 2D) = "white" {}
        [HideInInspector] _SplatTex2("Layer 2 (B)", 2D) = "white" {}
        [HideInInspector] _SplatTex1("Layer 1 (G)", 2D) = "white" {}
        [HideInInspector] _SplatTex0("Layer 0 (R)", 2D) = "white" {}

        _TileTexArr("Tile Texture Array", 2DArray) = "white" {}
        _TilemapTex("Tilemap (R)", 2D) = "red" {}
        _TilemapDim("Tilemap Dimension (in tiles)", Int) = 128
        _MaxIndex("Max Tileset Index", Int) = 255
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull Back
            ZWrite On
            ZTest LEqual
            Blend Off

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ VERTEXLIGHT_ON
            #pragma multi_compile_fog

            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #define PORTABLE_RUNTIME_V2_TERRAIN_TORCH_FRAGMENT 1
            #define PORTABLE_RUNTIME_V2_TERRAIN_CITY_LIGHT_CAP 1
            #include "PortableRuntimeV2ExteriorCityPointLights.cginc"

            UNITY_DECLARE_TEX2DARRAY(_TileTexArr);
            sampler2D _TilemapTex;
            float4 _TileTexArr_TexelSize;
            uint _MaxIndex;
            uint _TilemapDim;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv_MainTex : TEXCOORD0;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv_MainTex : TEXCOORD0;
                half3 lighting : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                float3 worldPosition : TEXCOORD3;
                float3 worldNormal : TEXCOORD4;
            };

            // Keep the stock tile orientation convention: identity, 90, 180,
            // and 270 degree rotations with their matching unit-tile offsets.
            static const float2x2 rotations[4] =
            {
                float2x2(1.0, 0.0, 0.0, 1.0),
                float2x2(0.0, 1.0, -1.0, 0.0),
                float2x2(-1.0, 0.0, 0.0, -1.0),
                float2x2(0.0, -1.0, 1.0, 0.0)
            };

            static const float2 translations[4] =
            {
                float2(0.0, 0.0),
                float2(0.0, 1.0),
                float2(1.0, 1.0),
                float2(1.0, 0.0)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv_MainTex = v.uv_MainTex;

                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 worldNormal = UnityObjectToWorldNormal(v.normal);
                float3 lightDirection = normalize(UnityWorldSpaceLightDir(worldPosition));
                half direct = saturate(dot(worldNormal, lightDirection));
                half3 ambient = max(ShadeSH9(float4(worldNormal, 1.0)), 0.0);
                half3 lighting = ambient + (_LightColor0.rgb * direct);
                lighting += PortableRuntimeV2ShadeExteriorCityPointLights(worldPosition, worldNormal);
                o.lighting = max(lighting, 0.0h);
                o.worldPosition = worldPosition;
                o.worldNormal = worldNormal;
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            float GetMipLevel(float2 uv, float4 textureSize)
            {
                float2 dx = ddx(uv * textureSize.z);
                float2 dy = ddy(uv * textureSize.w);
                float derivative = max(dot(dx, dx), dot(dy, dy));
                return 0.5 * log2(max(derivative, 0.000001)) - 0.5;
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 unwrappedUV = i.uv_MainTex * _TilemapDim;

                // Tilemap alpha stores the array slice in the upper bits and
                // the per-tile rotation in the lower two bits.
                uint tileData = (uint)(tex2D(_TilemapTex, floor(unwrappedUV) / _TilemapDim).a * _MaxIndex + 0.5);
                uint tileIndex = tileData >> 2;
                uint tileTransformation = tileData & 0x3;

                float2 tileUV = frac(unwrappedUV);
                float2 transformedTileUV = mul(rotations[tileTransformation], tileUV) + translations[tileTransformation];
                float3 arrayUV = float3(transformedTileUV, tileIndex);

                // Match the stock tilemap's continuous-UV mip choice so tile
                // rotations and boundaries do not produce derivative seams.
                float mipLevel = GetMipLevel(unwrappedUV, _TileTexArr_TexelSize);
                half4 albedo = UNITY_SAMPLE_TEX2DARRAY_SAMPLER_LOD(
                    _TileTexArr, _TileTexArr, arrayUV, mipLevel);
                half3 torchLighting = PortableRuntimeV2ShadePlayerTorchPerFragment(
                    i.worldPosition, normalize(i.worldNormal));
                half4 result = half4(albedo.rgb * max(i.lighting + torchLighting, 0.0h), albedo.a);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }

    FallBack Off
}
