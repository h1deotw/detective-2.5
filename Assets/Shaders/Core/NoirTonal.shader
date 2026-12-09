// Тональная структура кадра (референс «Silver Pines»): тёмный верх и низ, светлая полоса у горизонта,
// затемнение краёв, глубокие чёрные. Отдельный проход, NoirPostProcess и NoirToon не затронуты.
Shader "Hidden/Noir/Tonal"
{
    Properties
    {
        _Weight("Weight", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Overlay" }

        Pass
        {
            Name "NoirTonal"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X(_BlitTexture);

            CBUFFER_START(UnityPerMaterial)
                float _Weight;
                float _HorizonY;
                float _HorizonWidth;
                float _HorizonLift;
                half4 _HorizonTint;
                float _TopDark;
                float _TopStart;
                float _BottomDark;
                float _BottomEnd;
                float _SideDark;
                float _SideStart;
                float _BlackCrush;
                float _Contrast;
                float _Saturation;
            CBUFFER_END

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                o.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float3 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                if (_Weight <= 0.0001) return half4(src, 1);

                float3 col = src;

                // Контраст вокруг серого и лёгкое обесцвечивание
                float luma = dot(col, float3(0.2126, 0.7152, 0.0722));
                col = lerp(luma.xxx, col, _Saturation);
                col = (col - 0.5) * _Contrast + 0.5;

                // Глубокие чёрные: степень сжимает тени, света почти не трогает
                col = lerp(col, pow(max(col, 0.0), 1.0 + _BlackCrush), saturate(_BlackCrush));

                // Тёмное небо над светлой полосой горизонта
                float topMask = smoothstep(_TopStart, 1.0, uv.y);
                col *= 1.0 - _TopDark * topMask;

                // Тёмный передний план
                float bottomMask = 1.0 - smoothstep(0.0, max(_BottomEnd, 0.01), uv.y);
                col *= 1.0 - _BottomDark * bottomMask;

                // Тёмные края слева и справа
                float side = smoothstep(_SideStart, 1.0, abs(uv.x - 0.5) * 2.0);
                col *= 1.0 - _SideDark * side;

                // Светлая полоса просвета у горизонта (гауссиана по высоте)
                float t = (uv.y - _HorizonY) / max(_HorizonWidth, 0.01);
                float band = exp(-t * t);
                col += _HorizonTint.rgb * (_HorizonLift * band);

                col = max(col, 0.0);
                return half4(lerp(src, col, _Weight), 1);
            }
            ENDHLSL
        }
    }
}
