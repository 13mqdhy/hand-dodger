// Glowing rim ("fresnel") shader for the energy shield, asteroid outlines, the planet's
// atmosphere and the nova shockwave. Additive, so only the rim glows and the middle stays
// see-through. Set _Power to 0 to get a flat unlit glow (used for bullets). URP only.
Shader "HandDodger/Fresnel"
{
    Properties
    {
        _Color ("Color", Color) = (0.13, 0.88, 1, 1)
        _Power ("Rim sharpness (0 = flat)", Float) = 2.5
        _Intensity ("Intensity (>1 feeds Bloom)", Float) = 1.5
        _Fill ("Inner fill", Float) = 0.05
        _Flash ("Flash (0..1, set by script)", Float) = 0
        _Scan ("Scanline pattern strength", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend One One
        ZWrite Off
        Cull Back

        Pass
        {
            Name "Fresnel"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Power;
                float _Intensity;
                float _Fill;
                float _Flash;
                float _Scan;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(positionWS);
                OUT.positionOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float rim = pow(1.0 - saturate(dot(n, v)), max(_Power, 0.0001));
                if (_Power <= 0.0001) rim = 1.0;

                float scan = 1.0 + _Scan * (sin(IN.positionOS.y * 38.0 - _Time.y * 3.0) * 0.5 - 0.1);
                float fill = _Fill + 0.18 * _Flash;
                float glow = (rim * (1.0 + _Flash * 3.0) + fill) * scan;
                return half4(_Color.rgb * (glow * _Intensity), 1.0);
            }
            ENDHLSL
        }
    }
}
