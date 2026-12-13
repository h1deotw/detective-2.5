// Разделяемое гауссово размытие для слоя затемнения инвентаря.
// Проход 0 — горизонталь, проход 1 — вертикаль. Яркость источника режется по _ClampMax,
// чтобы фонари и светлые пятна не пробивали тёмную вуаль.
Shader "Hidden/InventoryDimBlur"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragH
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurRadius;
            float _ClampMax;

            fixed4 SampleClamped(float2 uv)
            {
                fixed4 c = tex2D(_MainTex, uv);
                float peak = max(c.r, max(c.g, c.b));
                if (_ClampMax > 0.0 && peak > _ClampMax)
                {
                    c.rgb *= _ClampMax / max(peak, 0.0001);
                }
                return c;
            }

            fixed4 fragH(v2f_img i) : SV_Target
            {
                float2 off = float2(_MainTex_TexelSize.x * _BlurRadius, 0.0);
                fixed4 sum = SampleClamped(i.uv) * 0.2270;
                sum += (SampleClamped(i.uv + off * 1.3846) + SampleClamped(i.uv - off * 1.3846)) * 0.3162;
                sum += (SampleClamped(i.uv + off * 3.2307) + SampleClamped(i.uv - off * 3.2307)) * 0.0702;
                return sum;
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragV
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurRadius;
            float _ClampMax;

            fixed4 SampleClamped(float2 uv)
            {
                fixed4 c = tex2D(_MainTex, uv);
                float peak = max(c.r, max(c.g, c.b));
                if (_ClampMax > 0.0 && peak > _ClampMax)
                {
                    c.rgb *= _ClampMax / max(peak, 0.0001);
                }
                return c;
            }

            fixed4 fragV(v2f_img i) : SV_Target
            {
                float2 off = float2(0.0, _MainTex_TexelSize.y * _BlurRadius);
                fixed4 sum = SampleClamped(i.uv) * 0.2270;
                sum += (SampleClamped(i.uv + off * 1.3846) + SampleClamped(i.uv - off * 1.3846)) * 0.3162;
                sum += (SampleClamped(i.uv + off * 3.2307) + SampleClamped(i.uv - off * 3.2307)) * 0.0702;
                return sum;
            }
            ENDCG
        }
    }
    Fallback Off
}
