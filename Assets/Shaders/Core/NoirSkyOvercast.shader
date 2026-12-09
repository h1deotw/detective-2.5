// Процедурное пасмурное небо: мягкие серые слои туч (domain warp), низкий контраст, светлый просвет у горизонта.
Shader "Noir/Sky/Overcast"
{
    Properties
    {
        _HorizonColor("Horizon (gap) color", Color) = (0.74, 0.76, 0.76, 1)
        _ZenithColor("Zenith color", Color) = (0.30, 0.33, 0.36, 1)
        _GradientHeight("Gradient height (dir.y)", Range(0.05, 1)) = 0.35
        _BelowColor("Below horizon color", Color) = (0.45, 0.48, 0.50, 1)

        _CloudDark("Cloud dark", Color) = (0.22, 0.24, 0.27, 1)
        _CloudLight("Cloud light", Color) = (0.55, 0.58, 0.60, 1)
        _CloudScale("Cloud scale", Range(0.2, 6)) = 1.1
        _Coverage("Coverage (threshold)", Range(0, 1)) = 0.5
        _Softness("Edge softness", Range(0.01, 0.5)) = 0.22
        _PerspOffset("Perspective offset", Range(0.02, 0.6)) = 0.18
        _WindSpeed("Wind speed", Range(0, 0.1)) = 0.008
        _WindDir("Wind direction (deg)", Range(0, 360)) = 15
        _Warp("Warp strength", Range(0, 3)) = 1.2

        _GapHeight("Gap height (dir.y)", Range(0, 0.4)) = 0.04
        _GapWidth("Gap width", Range(0.01, 0.4)) = 0.09
        _GapAmount("Gap amount", Range(0, 1)) = 0.6
        _Exposure("Exposure", Range(0.1, 3)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HorizonColor;
                half4 _ZenithColor;
                float _GradientHeight;
                half4 _BelowColor;
                half4 _CloudDark;
                half4 _CloudLight;
                float _CloudScale;
                float _Coverage;
                float _Softness;
                float _PerspOffset;
                float _WindSpeed;
                float _WindDir;
                float _Warp;
                float _GapHeight;
                float _GapWidth;
                float _GapAmount;
                float _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                p = 50.0 * frac(p * 0.3183099 + float2(0.71, 0.113));
                return frac(p.x * p.y * (p.x + p.y));
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    v += a * VNoise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                float y = dir.y;
                if (y < 0.0) return half4(_BelowColor.rgb * _Exposure, 1);

                float g = saturate(y / max(_GradientHeight, 0.01));
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(g, 0.6));

                float2 p = dir.xz / (y + _PerspOffset);
                float ang = radians(_WindDir);
                float2 q = p * _CloudScale + float2(cos(ang), sin(ang)) * (_Time.y * _WindSpeed);

                // Domain warp: вытянутые, перетекающие слои вместо шумовых пятен
                float2 w = float2(Fbm(q * 0.5 + 3.1), Fbm(q * 0.5 + 7.7)) - 0.5;
                float2 q2 = q + w * _Warp * 2.0;
                float n = Fbm(q2);
                float n2 = Fbm(q2 + float2(0.08, 0.12));

                float gap = exp(-pow((y - _GapHeight) / max(_GapWidth, 0.01), 2.0));
                float cov = _Coverage - _GapAmount * gap * 0.35;
                float density = smoothstep(cov - _Softness, cov + _Softness, n);

                // Мягкая светотень: светлее на краях, темнее в толще
                float lit = saturate((n - n2) * 3.0 + 0.5);
                float thick = saturate((n - cov) * 2.0);
                float3 cloud = lerp(_CloudLight.rgb, _CloudDark.rgb, saturate(thick * 0.7 + (1.0 - lit) * 0.3));

                float3 col = lerp(sky, cloud, density * (1.0 - gap * 0.55));
                // Дымка у горизонта
                col = lerp(col, _HorizonColor.rgb, exp(-y * 7.0) * 0.6);
                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
