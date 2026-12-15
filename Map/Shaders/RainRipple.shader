// Cincin riak air untuk splash hujan yang jatuh di permukaan horizontal.
// Digambar dengan Horizontal Billboard supaya benar-benar rebah di tanah.
Shader "BloodSlasher/RainRipple"
{
    Properties
    {
        _Tint        ("Tint", Color) = (0.85, 0.92, 1.0, 1.0)
        _Opacity     ("Opacity", Range(0, 3)) = 1.0
        _Brightness  ("Brightness", Range(0, 4)) = 1.0
        _RingRadius  ("Ring Radius", Range(0.05, 1.0)) = 0.62
        _RingWidth   ("Ring Width", Range(0.01, 0.6)) = 0.16
        _FillStrength("Fill", Range(0, 1)) = 0.35
        _HardEdge    ("Hard Edge", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off
        Offset -1, -1

        Pass
        {
            Name "RainRipple"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float  _Opacity;
                float  _Brightness;
                float  _RingRadius;
                float  _RingWidth;
                float  _FillStrength;
                float  _HardEdge;
            CBUFFER_END

            float _RainLightningBoost;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv          = IN.uv;
                OUT.color       = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 c = IN.uv - 0.5;
                float  r = length(c) * 2.0;

                // cincin tipis yang memudar ke luar
                float ring = saturate(1.0 - abs(r - _RingRadius) / max(_RingWidth, 0.001));
                ring = pow(ring, lerp(2.5, 1.0, _HardEdge));

                // kilau lembut di tengah (air memantul)
                float fill = saturate(1.0 - r) * _FillStrength;
                fill = pow(fill, 1.6);

                float a = max(ring, fill) * IN.color.a * _Opacity;

                // buang tepi kotak
                a *= saturate(1.0 - smoothstep(0.92, 1.0, r));
                if (a <= 0.001) discard;

                float3 rgb = _Tint.rgb * IN.color.rgb * _Brightness * (1.0 + _RainLightningBoost);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
