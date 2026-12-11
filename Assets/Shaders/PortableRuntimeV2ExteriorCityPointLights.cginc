#ifndef PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHTS_INCLUDED
#define PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHTS_INCLUDED

#define PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP 12

int _PortableRuntimeV2ExteriorCityPointLightCount;
float4 _PortableRuntimeV2ExteriorCityPointLightPositionRange[PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP];
float4 _PortableRuntimeV2ExteriorCityPointLightColor[PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP];
int _PortableRuntimeV2ExteriorCityPointLightUseLocalPayload;
int _PortableRuntimeV2ExteriorCityPointLightLocalCount;
float _PortableRuntimeV2ExteriorCityPointLightLocalIndices[PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP];
int _PortableRuntimeV2PlayerTorchCount;
float4 _PortableRuntimeV2PlayerTorchPositionRange;
float4 _PortableRuntimeV2PlayerTorchColor;
int _PortableRuntimeV2SkipDuplicateNativeCityLightWork;
int _PortableRuntimeV2CityLightEvalCap;
int _PortableRuntimeV2TerrainCityLightEvalCap;

int PortableRuntimeV2GetExteriorCityPointLightPayloadCount()
{
    int globalCount = min(
        _PortableRuntimeV2ExteriorCityPointLightCount,
        PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP);
    if (_PortableRuntimeV2ExteriorCityPointLightUseLocalPayload <= 0)
        return globalCount;

    return min(
        max(_PortableRuntimeV2ExteriorCityPointLightLocalCount, 0),
        globalCount);
}

int PortableRuntimeV2GetExteriorCityPointLightPayloadIndex(
    int localIndex,
    int globalCount)
{
    if (_PortableRuntimeV2ExteriorCityPointLightUseLocalPayload <= 0)
        return localIndex;

    int payloadIndex = (int)floor(
        _PortableRuntimeV2ExteriorCityPointLightLocalIndices[localIndex] + 0.5);
    if (payloadIndex < 0 || payloadIndex >= globalCount)
        return -1;

    return payloadIndex;
}

bool PortableRuntimeV2IsSelectedPayloadPointLight(
    float3 candidatePosition,
    int cityLightCount)
{
    int globalCount = min(
        _PortableRuntimeV2ExteriorCityPointLightCount,
        PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP);
    int payloadCount = min(
        cityLightCount,
        PortableRuntimeV2GetExteriorCityPointLightPayloadCount());
    for (int localIndex = 0; localIndex < PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP; localIndex++)
    {
        if (localIndex >= payloadCount)
            break;

        int payloadIndex = PortableRuntimeV2GetExteriorCityPointLightPayloadIndex(
            localIndex,
            globalCount);
        if (payloadIndex < 0)
            continue;

        float3 positionDelta = candidatePosition - _PortableRuntimeV2ExteriorCityPointLightPositionRange[payloadIndex].xyz;
        if (dot(positionDelta, positionDelta) <= 0.0001)
            return true;
    }

    return false;
}

bool PortableRuntimeV2IsPlayerTorchVertexLightCandidate(
    float3 candidatePosition,
    half3 candidateColor)
{
    if (_PortableRuntimeV2PlayerTorchCount <= 0)
        return false;

    float range = _PortableRuntimeV2PlayerTorchColor.a;
    if (range <= 0.0)
        return false;

    // Unity can publish the same point light in its per-renderer vertex-light
    // list a few centimeters after the LateUpdate payload. Identify it by a
    // tight position and color match; the custom payload remains authoritative
    // for Torch range and falloff, so Unity's attenuation field is not an
    // identity check. A nearby differently colored city lamp stays independent.
    float3 positionDelta = candidatePosition - _PortableRuntimeV2PlayerTorchPositionRange.xyz;
    if (dot(positionDelta, positionDelta) > 0.0625)
        return false;

    float3 colorDelta = candidateColor - _PortableRuntimeV2PlayerTorchColor.rgb;
    if (dot(colorDelta, colorDelta) > 0.0025)
        return false;

    // Unity's built-in per-renderer attenuation field is not stable enough
    // to identify this source across ForceVertex/Auto light variants. The
    // short position match plus color match uniquely identifies the moving
    // player Torch without suppressing a nearby differently colored lamp.
    return true;
}

void PortableRuntimeV2ConsiderPointLightForTopFour(
    float3 worldPosition,
    float3 worldNormal,
    float3 lightPosition,
    half3 lightColor,
    float attenuationCoefficient,
    float attenuationRange,
    float spatialRangeSquared,
    bool useQuadraticRangeCoefficient,
    inout half3 bestContribution0,
    inout half3 bestContribution1,
    inout half3 bestContribution2,
    inout half3 bestContribution3,
    inout half bestLuminance0,
    inout half bestLuminance1,
    inout half bestLuminance2,
    inout half bestLuminance3)
{
    float3 toLight = lightPosition - worldPosition;
    float distanceSquared = dot(toLight, toLight);
    // The global selector bypasses Unity's per-renderer light admission.
    // Bound selected lights by their stable maximum range. Animated Light.range
    // remains in the attenuation coefficient, so coarse triangles do not pop
    // as the live radius crosses a vertex.
    UNITY_BRANCH
    if (spatialRangeSquared > 0.0 && distanceSquared >= spatialRangeSquared)
        return;

    // Clamp only after the cutoff: a rejected lamp costs one dot and one compare.
    distanceSquared = max(distanceSquared, 0.000001);

    if (useQuadraticRangeCoefficient)
        attenuationCoefficient = 25.0 / max(attenuationRange * attenuationRange, 0.000001);

    // Scale the normal dot by the inverse distance instead of scaling the
    // light vector: same half result, two fewer vector ops.
    half diffuse = max(dot(worldNormal, toLight) * rsqrt(distanceSquared), 0.0h);
    // Match Unity's quadratic vertex-light falloff coefficient (25 / range^2).
    half attenuation = rcp(1.0 + distanceSquared * attenuationCoefficient);
    half energy = diffuse * attenuation;
    half3 contribution = max(lightColor, 0.0h) * energy;
    half luminance = dot(contribution, half3(0.2126h, 0.7152h, 0.0722h));

    // Keep the four strongest local contributions. Selection is per vertex, so
    // a nearby lamp can replace renderer-wide lights that do not illuminate it.
    // One guard plus a branchless four-slot network: a losing lamp costs a
    // single compare instead of four, and every winning outcome runs the same
    // select chain on Mali.
    if (luminance > bestLuminance3)
    {
        bool slot0 = luminance > bestLuminance0;
        bool slot1 = luminance > bestLuminance1;
        bool slot2 = luminance > bestLuminance2;
        half3 next0 = slot0 ? contribution : bestContribution0;
        half3 next1 = slot0 ? bestContribution0 : (slot1 ? contribution : bestContribution1);
        half3 next2 = slot1 ? bestContribution1 : (slot2 ? contribution : bestContribution2);
        half3 next3 = slot2 ? bestContribution2 : contribution;
        half nextL0 = slot0 ? luminance : bestLuminance0;
        half nextL1 = slot0 ? bestLuminance0 : (slot1 ? luminance : bestLuminance1);
        half nextL2 = slot1 ? bestLuminance1 : (slot2 ? luminance : bestLuminance2);
        half nextL3 = slot2 ? bestLuminance2 : luminance;
        bestContribution0 = next0;
        bestContribution1 = next1;
        bestContribution2 = next2;
        bestContribution3 = next3;
        bestLuminance0 = nextL0;
        bestLuminance1 = nextL1;
        bestLuminance2 = nextL2;
        bestLuminance3 = nextL3;
    }
}

half3 PortableRuntimeV2ShadeExteriorCityPointLights(float3 worldPosition, float3 worldNormal)
{
    int globalCityLightCount = min(
        _PortableRuntimeV2ExteriorCityPointLightCount,
        PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP);
    int cityLightCount = PortableRuntimeV2GetExteriorCityPointLightPayloadCount();
    int playerTorchCount = min(_PortableRuntimeV2PlayerTorchCount, 1);
    // Diagnostic cap: how many lamps one vertex evaluates. The result is
    // still the top four contributions, so a small cap mostly drops lamps
    // that would lose the top-four selection anyway.
    int evalCap = clamp(_PortableRuntimeV2CityLightEvalCap, 0,
                        PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP);
#if defined(PORTABLE_RUNTIME_V2_TERRAIN_CITY_LIGHT_CAP)
    evalCap = min(evalCap, clamp(_PortableRuntimeV2TerrainCityLightEvalCap, 0,
                                 PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP));
#endif
    cityLightCount = min(cityLightCount, evalCap);

#if defined(VERTEXLIGHT_ON)
    if (cityLightCount <= 0 && playerTorchCount <= 0)
    {
        return Shade4PointLights(
            unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0,
            unity_LightColor[0], unity_LightColor[1],
            unity_LightColor[2], unity_LightColor[3],
            unity_4LightAtten0, worldPosition, worldNormal);
    }
#else
    if (cityLightCount <= 0 && playerTorchCount <= 0)
        return 0.0h;
#endif

    half3 bestContribution0 = 0.0h;
    half3 bestContribution1 = 0.0h;
    half3 bestContribution2 = 0.0h;
    half3 bestContribution3 = 0.0h;
    half bestLuminance0 = -1.0h;
    half bestLuminance1 = -1.0h;
    half bestLuminance2 = -1.0h;
    half bestLuminance3 = -1.0h;

    for (int localIndex = 0; localIndex < PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP; localIndex++)
    {
        if (localIndex >= cityLightCount)
            break;

        int payloadIndex = PortableRuntimeV2GetExteriorCityPointLightPayloadIndex(
            localIndex,
            globalCityLightCount);
        if (payloadIndex < 0)
            continue;

        float4 positionAndRange = _PortableRuntimeV2ExteriorCityPointLightPositionRange[payloadIndex];
        float spatialRangeSquared = positionAndRange.w * positionAndRange.w;
        PortableRuntimeV2ConsiderPointLightForTopFour(
            worldPosition,
            worldNormal,
            positionAndRange.xyz,
            _PortableRuntimeV2ExteriorCityPointLightColor[payloadIndex].rgb,
            0.0,
            _PortableRuntimeV2ExteriorCityPointLightColor[payloadIndex].a,
            spatialRangeSquared,
            true,
            bestContribution0,
            bestContribution1,
            bestContribution2,
            bestContribution3,
            bestLuminance0,
            bestLuminance1,
            bestLuminance2,
            bestLuminance3);
    }

#if !defined(PORTABLE_RUNTIME_V2_TERRAIN_TORCH_FRAGMENT) && !defined(PORTABLE_RUNTIME_V2_PLAYER_TORCH_FRAGMENT)
    if (playerTorchCount > 0)
    {
        float4 positionAndRange = _PortableRuntimeV2PlayerTorchPositionRange;
        PortableRuntimeV2ConsiderPointLightForTopFour(
            worldPosition,
            worldNormal,
            positionAndRange.xyz,
            _PortableRuntimeV2PlayerTorchColor.rgb,
            0.0,
            _PortableRuntimeV2PlayerTorchColor.a,
            positionAndRange.w * positionAndRange.w,
            true,
            bestContribution0,
            bestContribution1,
            bestContribution2,
            bestContribution3,
            bestLuminance0,
            bestLuminance1,
            bestLuminance2,
            bestLuminance3);
    }
#endif

#if defined(VERTEXLIGHT_ON)
    half3 additionalLightColor0 = unity_LightColor[0].rgb;
    half3 additionalLightColor1 = unity_LightColor[1].rgb;
    half3 additionalLightColor2 = unity_LightColor[2].rgb;
    half3 additionalLightColor3 = unity_LightColor[3].rgb;
    float3 candidatePosition0 = float3(unity_4LightPosX0.x, unity_4LightPosY0.x, unity_4LightPosZ0.x);
    float3 candidatePosition1 = float3(unity_4LightPosX0.y, unity_4LightPosY0.y, unity_4LightPosZ0.y);
    float3 candidatePosition2 = float3(unity_4LightPosX0.z, unity_4LightPosY0.z, unity_4LightPosZ0.z);
    float3 candidatePosition3 = float3(unity_4LightPosX0.w, unity_4LightPosY0.w, unity_4LightPosZ0.w);
    bool redundantCityLight0 = false;
    bool redundantCityLight1 = false;
    bool redundantCityLight2 = false;
    bool redundantCityLight3 = false;

    if (cityLightCount > 0 || playerTorchCount > 0)
    {
        redundantCityLight0 = PortableRuntimeV2IsSelectedPayloadPointLight(candidatePosition0, cityLightCount);
        bool isPlayerTorch0 = PortableRuntimeV2IsPlayerTorchVertexLightCandidate(
            candidatePosition0, unity_LightColor[0].rgb);
        if (redundantCityLight0 || isPlayerTorch0)
            additionalLightColor0 = 0.0h;
        redundantCityLight1 = PortableRuntimeV2IsSelectedPayloadPointLight(candidatePosition1, cityLightCount);
        bool isPlayerTorch1 = PortableRuntimeV2IsPlayerTorchVertexLightCandidate(
            candidatePosition1, unity_LightColor[1].rgb);
        if (redundantCityLight1 || isPlayerTorch1)
            additionalLightColor1 = 0.0h;
        redundantCityLight2 = PortableRuntimeV2IsSelectedPayloadPointLight(candidatePosition2, cityLightCount);
        bool isPlayerTorch2 = PortableRuntimeV2IsPlayerTorchVertexLightCandidate(
            candidatePosition2, unity_LightColor[2].rgb);
        if (redundantCityLight2 || isPlayerTorch2)
            additionalLightColor2 = 0.0h;
        redundantCityLight3 = PortableRuntimeV2IsSelectedPayloadPointLight(candidatePosition3, cityLightCount);
        bool isPlayerTorch3 = PortableRuntimeV2IsPlayerTorchVertexLightCandidate(
            candidatePosition3, unity_LightColor[3].rgb);
        if (redundantCityLight3 || isPlayerTorch3)
            additionalLightColor3 = 0.0h;
    }

    if (_PortableRuntimeV2SkipDuplicateNativeCityLightWork <= 0 || !redundantCityLight0)
        PortableRuntimeV2ConsiderPointLightForTopFour(
            worldPosition, worldNormal,
            candidatePosition0,
            additionalLightColor0, unity_4LightAtten0.x, 0.0, 0.0, false,
            bestContribution0, bestContribution1, bestContribution2, bestContribution3,
            bestLuminance0, bestLuminance1, bestLuminance2, bestLuminance3);
    if (_PortableRuntimeV2SkipDuplicateNativeCityLightWork <= 0 || !redundantCityLight1)
        PortableRuntimeV2ConsiderPointLightForTopFour(
            worldPosition, worldNormal,
            candidatePosition1,
            additionalLightColor1, unity_4LightAtten0.y, 0.0, 0.0, false,
            bestContribution0, bestContribution1, bestContribution2, bestContribution3,
            bestLuminance0, bestLuminance1, bestLuminance2, bestLuminance3);
    if (_PortableRuntimeV2SkipDuplicateNativeCityLightWork <= 0 || !redundantCityLight2)
        PortableRuntimeV2ConsiderPointLightForTopFour(
            worldPosition, worldNormal,
            candidatePosition2,
            additionalLightColor2, unity_4LightAtten0.z, 0.0, 0.0, false,
            bestContribution0, bestContribution1, bestContribution2, bestContribution3,
            bestLuminance0, bestLuminance1, bestLuminance2, bestLuminance3);
    if (_PortableRuntimeV2SkipDuplicateNativeCityLightWork <= 0 || !redundantCityLight3)
        PortableRuntimeV2ConsiderPointLightForTopFour(
            worldPosition, worldNormal,
            candidatePosition3,
            additionalLightColor3, unity_4LightAtten0.w, 0.0, 0.0, false,
            bestContribution0, bestContribution1, bestContribution2, bestContribution3,
            bestLuminance0, bestLuminance1, bestLuminance2, bestLuminance3);
#endif

    return bestContribution0 + bestContribution1 + bestContribution2 + bestContribution3;
}

half3 PortableRuntimeV2ShadePlayerTorchPerFragment(float3 worldPosition, float3 worldNormal)
{
    if (_PortableRuntimeV2PlayerTorchCount <= 0)
        return 0.0h;

    float4 positionAndRange = _PortableRuntimeV2PlayerTorchPositionRange;
    float spatialRange = positionAndRange.w;
    float attenuationRange = _PortableRuntimeV2PlayerTorchColor.a;
    if (spatialRange <= 0.0 || attenuationRange <= 0.0)
        return 0.0h;

    float3 toLight = positionAndRange.xyz - worldPosition;
    float distanceSquared = max(dot(toLight, toLight), 0.000001);
    if (distanceSquared >= spatialRange * spatialRange)
        return 0.0h;

    float inverseDistance = rsqrt(distanceSquared);
    half diffuse = max(dot(worldNormal, toLight * inverseDistance), 0.0h);
    half attenuation = rcp(1.0 + distanceSquared * (25.0 / max(attenuationRange * attenuationRange, 0.000001)));
    // Stock per-pixel point lights fade smoothly through their outer range.
    // Keep the interior quadratic response intact, then taper the Torch over
    // the measured outer 18% instead of holding full quadratic energy to a
    // hard edge. This is Torch-only; city lights remain on their bounded
    // top-four vertex path.
    float normalizedDistance = distanceSquared * inverseDistance / spatialRange;
    half rangeFade = saturate((1.0 - normalizedDistance) / 0.18);
    return max(_PortableRuntimeV2PlayerTorchColor.rgb, 0.0h) * diffuse * attenuation * rangeFade;
}

#endif
