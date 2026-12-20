// A cheap procedural gas-giant: banded colours, a day/night terminator and a glowing
// atmosphere rim. Unlit (no fog), so it stays visible no matter how far away it is. URP only.
Shader "HandDodger/Planet"
{
    Properties
    {
        _ColorA ("Band colour A", Color) = (0.55, 0.36, 1, 1)
        _ColorB ("Band colour B", Color) = (0.1, 0.12, 0.35, 1)
        _ColorC ("Atmosphere colour", Color) = (1, 0.24, 0.6, 1)
        _LightDir ("Light direction (world)", Vector) = (0.6, -0.2, 0.8, 0)
        _Bands ("Band count", Float) = 9
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Planet"
            ZWrite On
            Cull Back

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
                float3 normalOS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA;
                half4 _ColorB;
                half4 _ColorC;
                float4 _LightDir;
                float _Bands;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(positionWS);
                OUT.normalOS = normalize(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float3 o = IN.normalOS;

                // swirly bands from a few layered sines
                float warp = sin(o.x * 5.0 + o.z * 3.0) * 0.35 + sin(o.z * 9.0 - o.x * 4.0) * 0.12;
                float b = sin((o.y + warp * 0.25) * _Bands) * 0.5 + 0.5;
                float b2 = sin((o.y * 2.3 - warp * 0.2) * _Bands + 1.7) * 0.5 + 0.5;
                float3 albedo = lerp(_ColorB.rgb, _ColorA.rgb, saturate(b * 0.7 + b2 * 0.3));

                float3 L = normalize(-_LightDir.xyz);
                float diff = saturate(dot(n, L));
                float light = lerp(0.07, 1.0, smoothstep(0.0, 0.7, diff));

                float rim = pow(1.0 - saturate(dot(n, v)), 3.0);
                float3 col = albedo * light * 1.1 + _ColorC.rgb * rim * (0.4 + diff * 1.6);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
