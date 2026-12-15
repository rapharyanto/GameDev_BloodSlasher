// Shader hujan berbasis UV untuk quad besar yang mengikuti kamera.
// Tidak memakai partikel, jadi tidak ada masalah orientasi billboard:
// garis hujan selalu vertikal di layar, dengan kemiringan kecil yang wajar.
Shader "BloodSlasher/RainScreen"
{
    Properties
    {
        _Color        ("Warna Hujan", Color) = (0.78, 0.85, 1.0, 0.55)
        _Density      ("Kerapatan", Float) = 420.0
        _Speed        ("Kecepatan", Float) = 1.6
        _Length       ("Panjang Streak", Range(0.005, 0.5)) = 0.06
        _Width        ("Lebar Streak", Range(0.002, 0.2)) = 0.012
        _Slant        ("Kemiringan", Range(-0.5, 0.5)) = 0.06
        _Fade         ("Kelembutan", Range(0.1, 8.0)) = 3.0
        _Brightness   ("Kecerahan", Range(0.0, 3.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "RainScreen"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float4 _Color;
            float _Density;
            float _Speed;
            float _Length;
            float _Width;
            float _Slant;
            float _Fade;
            float _Brightness;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            // Hash tanpa tekstur
            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;

                // kemiringan: geser x mengikuti y
                uv.x += uv.y * _Slant;

                // grid kolom & baris
                float2 g = uv * float2(_Density, _Density * 0.55);
                g.y += _Time.y * _Speed * _Density * 0.55;

                float2 cell = floor(g);
                float2 f = frac(g);

                // satu streak per sel, posisi acak
                float rnd = hash21(cell);
                float rnd2 = hash21(cell + 17.3);

                // geser horizontal acak dalam sel
                float cx = 0.15 + rnd * 0.7;
                float dx = abs(f.x - cx);
                float lineX = 1.0 - smoothstep(0.0, _Width, dx);

                // panjang streak: hanya bagian atas sel
                float len = 0.15 + rnd2 * 0.55;
                float lineY = saturate((len - f.y) / max(len, 0.001));

                // ekor memudar
                float tail = pow(lineY, _Fade);

                // sebagian sel kosong supaya tidak terlalu rapat
                float gate = step(0.35, hash21(cell + 91.7));

                float a = lineX * tail * gate * _Color.a;

                // sedikit kilau di ujung atas streak
                a *= 0.75 + 0.45 * (1.0 - lineY);

                return half4(_Color.rgb * _Brightness, a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
