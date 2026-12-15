// Streak hujan untuk Stretched Billboard particle.
// - Lebar & panjang dihitung prosedural (tanpa tekstur) supaya tepi selalu lembut
//   dan tidak pernah terlihat "kotak" saat partikel memanjang.
// - Soft particles: streak yang menembus dinding/tanah memudar, bukan terpotong keras.
// - _RainLightningBoost (global) membuat hujan ikut menyala saat petir menyambar.
Shader "BloodSlasher/RainStreak"
{
    Properties
    {
        _Tint        ("Tint", Color) = (0.80, 0.87, 1.0, 1.0)
        _Opacity     ("Opacity", Range(0, 4)) = 1.6
        _Brightness  ("Brightness", Range(0, 4)) = 1.6
        _SoftFade    ("Soft Fade (meter)", Range(0.01, 6)) = 0.8
        _EdgeSoft    ("Edge Softness", Range(0.05, 1.0)) = 0.45
        _HeadSharp   ("Head Sharpness", Range(0.4, 4.0)) = 1.3
        _CoreBoost   ("Core Boost", Range(0, 1)) = 0.25
        _Flip        ("Flip", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        // Additive: hujan hanya MENAMBAH cahaya, tidak pernah menggelapkan scene.
        // Dengan alpha blending biasa, tetes yang menumpuk di depan objek gelap
        // justru membuat gambar makin gelap (terlihat seperti asap, bukan air).
        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "RainStreak"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float  _Opacity;
                float  _Brightness;
                float  _SoftFade;
                float  _EdgeSoft;
                float  _HeadSharp;
                float  _CoreBoost;
                float  _Flip;
            CBUFFER_END

            // Global, di-set oleh StormNightWeather saat petir menyambar.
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
                // ---------------------------------------------------------
                // Deteksi sumbu panjang streak secara otomatis.
                //
                // Quad hasil render mode Stretch berbentuk persegi panjang:
                // satu sumbu UV membentang sepanjang streak, satu lagi selebar
                // streak. Unity tidak mendokumentasikan sumbu mana yang mana,
                // dan perilakunya bisa berbeda antar versi.
                //
                // Trik: turunan (derivative) UV terhadap piksel layar. Sumbu
                // yang MEMBENTANG PANJANG punya perubahan UV per piksel yang
                // jauh lebih kecil (karena 0..1 menutupi jarak layar panjang).
                // Sumbu selebar streak punya turunan besar.
                // ---------------------------------------------------------
                float dux = length(float2(ddx(IN.uv.x), ddy(IN.uv.x)));
                float duy = length(float2(ddx(IN.uv.y), ddy(IN.uv.y)));

                // uvLong = sumbu memanjang, uvAcross = sumbu melebar.
                // CATATAN: ini skalar (float), bukan float2. Sebelumnya ditulis
                // float2 sehingga terjadi konversi implisit yang membuat bentuk
                // streak rusak/melebar seperti balok.
                float uvLong   = (dux <= duy) ? IN.uv.x : IN.uv.y;
                float uvAcross = (dux <= duy) ? IN.uv.y : IN.uv.x;

                // --- LEBAR: 0 di tengah, 1 di tepi ---
                float across = abs(uvAcross - 0.5) * 2.0;
                float edge = 1.0 - smoothstep(_EdgeSoft, 1.0, across);
                // Inti dibuat lebih pekat supaya garis air benar-benar terbaca,
                // bukan gradien tipis yang hilang di latar gelap.
                edge = pow(saturate(edge), 0.5);

                // --- PANJANG: kepala (1) -> ekor (0) ---
                float along = lerp(uvLong, 1.0 - uvLong, step(0.5, _Flip));
                float head = pow(saturate(along), _HeadSharp);

                // Inti terang di tengah garis, meniru pantulan cahaya pada air.
                float core = lerp(1.0, 0.7 + 0.3 * edge, _CoreBoost);

                float alpha = edge * head * core * IN.color.a;

                // --- soft particle fade ---
                // Hanya aktif kalau depth texture tersedia; kalau tidak, soft = 1
                // supaya hujan tetap terlihat (jangan sampai hilang total).
                float2 screenUV = IN.positionHCS.xy / _ScaledScreenParams.xy;
                float  sceneZ   = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float  partZ    = IN.positionHCS.w;
                float  soft     = saturate((sceneZ - partZ) / max(_SoftFade, 0.001));
                soft = lerp(1.0, soft, step(0.001, sceneZ));
                alpha *= max(soft, 0.15);

                alpha *= _Opacity;
                if (alpha <= 0.002) discard;

                float3 rgb = _Tint.rgb * IN.color.rgb;
                rgb *= _Brightness * (1.0 + _RainLightningBoost);

                // Blend additive (One One): yang dikirim ke layar adalah rgb*alpha,
                // jadi alpha dipakai sebagai intensitas. Nilai dijaga rendah supaya
                // hujan deras tidak "membakar" layar jadi putih.
                alpha = saturate(alpha) * 0.35;
                return half4(rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
