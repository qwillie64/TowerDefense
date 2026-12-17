// 天空的動態迷霧：以視線方向取樣 3D 雜訊（FBM 加上兩層區域扭曲），混合三種顏色
// （黑、暗紫、暗桃紅），隨時間流動。畫在天空球內側（Cull Front），Background 佇列、ZTest Always、
// 不寫入深度，所以場景中所有物件都會畫在迷霧之上；迷霧本身不遮擋任何東西。
// _Alpha 為整體不透明度，淡出時由 SkyFogDome 調整；_Speed 為流動速度。
Shader "CyberWizard/SkyFog"
{
    Properties
    {
        _ColorDark("Dark (Black)", Color) = (0.01, 0.005, 0.015, 1)
        _ColorMid("Mid (Dark Purple)", Color) = (0.16, 0.04, 0.24, 1)
        _ColorAccent("Accent (Dark Rose)", Color) = (0.5, 0.06, 0.2, 1)
        _Speed("Flow Speed", Float) = 0.05
        _Scale("Noise Scale", Float) = 2.2
        _Warp("Warp Strength", Float) = 1.6
        _AccentAmount("Accent Amount", Range(0, 1)) = 0.8
        _Alpha("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "IgnoreProjector" = "True"
            "PreviewType" = "Skybox"
        }

        Pass
        {
            Name "SkyFog"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Front
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorDark;
                half4 _ColorMid;
                half4 _ColorAccent;
                float _Speed;
                float _Scale;
                float _Warp;
                half _AccentAmount;
                half _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(Hash(i + float3(0, 0, 0)), Hash(i + float3(1, 0, 0)), f.x),
                         lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                         lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y),
                    f.z);
            }

            float Fbm(float3 p)
            {
                float value = 0.0;
                float amplitude = 0.5;
                for (int octave = 0; octave < 5; octave++)
                {
                    value += amplitude * ValueNoise(p);
                    p = p * 2.02 + float3(1.7, 9.2, 4.1);
                    amplitude *= 0.5;
                }

                return value;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.positionWS - _WorldSpaceCameraPos.xyz);
                float time = _Time.y * _Speed;
                float3 p = direction * _Scale;

                // 兩層區域扭曲：雜訊推動雜訊，形成流體般的絲狀紋理。
                float3 q = float3(Fbm(p + float3(0.0, time, 0.0)),
                                  Fbm(p + float3(5.2, 1.3, -time)),
                                  Fbm(p + float3(-time, 2.8, 7.1)));
                float3 r = float3(Fbm(p + _Warp * q + float3(1.7, 9.2, 0.0) + time * 0.7),
                                  Fbm(p + _Warp * q + float3(8.3, 2.8, 0.0) - time * 0.5),
                                  0.0);
                float body = Fbm(p + _Warp * float3(r.xy, q.z));

                // 底色由黑到暗紫；扭曲最強處出現暗桃紅的流紋。
                half3 color = lerp(_ColorDark.rgb, _ColorMid.rgb, smoothstep(0.35, 0.75, body));
                float streak = smoothstep(0.42, 0.68, r.x) * smoothstep(0.3, 0.62, q.y);
                color = lerp(color, _ColorAccent.rgb, saturate(streak * _AccentAmount));
                color = lerp(color, _ColorDark.rgb, smoothstep(0.62, 0.9, length(q - 0.5) * 1.4) * 0.6);
                return half4(color, _Alpha);
            }
            ENDHLSL
        }
    }
}
