// Aracın üzerine çizilen kir / köpük / su / cila katmanı.
// Değerler araç çevresindeki 3B ızgarada (Texture3D) tutulur; böylece her modelle, UV gerektirmeden çalışır.
Shader "KopukGaraj/WashOverlay"
{
    Properties
    {
        _DirtTex ("Kir (toz, yol kiri, köpük, su)", 3D) = "black" {}
        _StateTex ("Durum (cila, leke, çizik, kimyasal)", 3D) = "black" {}
        _StainTex ("Lekeler (miktar, tür, ıslaklık)", 3D) = "black" {}
        _BoundsMin ("Izgara başlangıcı", Vector) = (0,0,0,0)
        _BoundsSize ("Izgara boyutu", Vector) = (1,1,1,0)
        _DustColor ("Toz rengi", Color) = (0.56,0.48,0.37,1)
        _GrimeColor ("Yol kiri rengi", Color) = (0.24,0.20,0.16,1)
        // dünya > araç dönüşümünün ilk üç satırı (her araç kendi malzemesine yazar)
        [HideInInspector] _W2C0 ("W2C0", Vector) = (1,0,0,0)
        [HideInInspector] _W2C1 ("W2C1", Vector) = (0,1,0,0)
        [HideInInspector] _W2C2 ("W2C2", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            #define _ALPHAPREMULTIPLY_ON 1
            #define _SURFACE_TYPE_TRANSPARENT 1

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE3D(_DirtTex);  SAMPLER(sampler_DirtTex);
            TEXTURE3D(_StateTex); SAMPLER(sampler_StateTex);
            TEXTURE3D(_StainTex); SAMPLER(sampler_StainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BoundsMin;
                float4 _BoundsSize;
                half4 _DustColor;
                half4 _GrimeColor;
                float4 _W2C0, _W2C1, _W2C2;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogCoord   : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.fogCoord = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float h3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float vn(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h3(i), h3(i + float3(1,0,0)), f.x), lerp(h3(i + float3(0,1,0)), h3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h3(i + float3(0,0,1)), h3(i + float3(1,0,1)), f.x), lerp(h3(i + float3(0,1,1)), h3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm(float3 p) { return 0.5 * vn(p) + 0.3 * vn(p * 2.07) + 0.2 * vn(p * 4.13); }
            float h2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float2 cell(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p); float md = 8.0; float id = 0.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = float2(h2(i + g), h2(i + g + 17.3));
                    float2 r = g + o - f; float d = dot(r, r);
                    if (d < md) { md = d; id = h2(i + g + 5.1); }
                }
                return float2(sqrt(md), id);
            }
            void Over(inout half3 col, inout half a, half3 c, half ca)
            {
                col = c * ca + col * (1.0 - ca);
                a = ca + a * (1.0 - ca);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float4 pw = float4(i.positionWS, 1.0);
                float3 pc = float3(dot(_W2C0, pw), dot(_W2C1, pw), dot(_W2C2, pw));
                float3 uvw = (pc - _BoundsMin.xyz) / _BoundsSize.xyz;
                half4 A = SAMPLE_TEXTURE3D(_DirtTex, sampler_DirtTex, uvw);   // toz, yol kiri, köpük, su
                half4 S = SAMPLE_TEXTURE3D(_StateTex, sampler_StateTex, uvw); // cila, leke, çizik, kimyasal

                float3 nW = normalize(i.normalWS);
                float3 nC = normalize(float3(dot(_W2C0.xyz, nW), dot(_W2C1.xyz, nW), dot(_W2C2.xyz, nW)));
                float3 an = abs(nC);
                float2 pp = (an.x > an.y && an.x > an.z) ? pc.yz : ((an.y > an.z) ? pc.xz : pc.xy);

                float nA = fbm(pc * 5.0);
                float nB = vn(pc * 42.0);
                half dirtAmt = A.x + A.y;
                half wet = saturate(A.w);
                half foamV = A.z;
                half waxV = saturate(S.x);

                half3 col = 0; half a = 0;

                // ıslaklık: boyayı biraz koyulaştırır
                Over(col, a, half3(0,0,0), 0.10 * wet);

                // kireç lekeleri
                float2 cs = cell(pp * 14.0 + 7.3);
                half ring = smoothstep(0.08, 0.0, abs(cs.x - 0.27)) * step(0.3, cs.y);
                half spot = saturate(S.y) * (ring * 0.85 + 0.12);
                Over(col, a, half3(0.82, 0.82, 0.78), spot * 0.55);

                // çizikler
                half st = vn(float3(pp.x * 2.5, pp.y * 150.0, 0.0)) * vn(float3(pp.x * 150.0, pp.y * 2.5, 3.0));
                Over(col, a, half3(0.75, 0.75, 0.75), saturate(S.z) * smoothstep(0.3, 0.75, st) * 0.45);

                // kir
                half gDirt = smoothstep(0.1, 0.85, dirtAmt * (0.6 + 0.8 * nA));
                half grR = saturate(A.y / (dirtAmt + 0.001));
                half3 dcol = lerp(_DustColor.rgb, _GrimeColor.rgb, grR) * (0.78 + 0.44 * nB);
                dcol *= 1.0 - 0.38 * wet;
                Over(col, a, dcol, gDirt * 0.97);

                // lekeler: kuş pisliği, böcek kalıntısı, ağaç reçinesi
                half4 SX = SAMPLE_TEXTURE3D(_StainTex, sampler_StainTex, uvw);
                half sapGloss = 0;
                if (SX.r > 0.02)
                {
                    int sType = (int)round(SX.g * 3.0);
                    half sAmt = SX.r, sSoak = SX.b;
                    if (sType == 1)
                    {
                        half bn = fbm(pc * 55.0);
                        half m = smoothstep(0.25, 0.45, sAmt * (0.7 + 0.6 * bn));
                        half3 c = lerp(half3(0.92, 0.91, 0.87), half3(0.32, 0.29, 0.24), smoothstep(0.72, 0.82, vn(pc * 140.0)) * step(0.75, sAmt));
                        c *= lerp(1.0, 0.82, sSoak);
                        Over(col, a, c, m * 0.97);
                    }
                    else if (sType == 2)
                    {
                        float2 bc = cell(pp * 95.0);
                        half m = saturate(sAmt * 1.4);
                        half smear = smoothstep(0.34, 0.2, bc.x) * step(0.7, bc.y);
                        half speck = smoothstep(0.2, 0.1, bc.x) * step(0.4, bc.y);
                        Over(col, a, half3(0.5, 0.42, 0.16), smear * m * 0.6);
                        Over(col, a, half3(0.04, 0.035, 0.03), speck * m * 0.95);
                    }
                    else if (sType == 3)
                    {
                        float2 rc = cell(pp * 38.0 + 3.1);
                        half drop = smoothstep(0.3, 0.17, rc.x) * step(0.35, rc.y) * saturate(sAmt * 1.4);
                        Over(col, a, half3(0.55, 0.3, 0.05), drop * 0.85);
                        sapGloss = drop;
                    }
                }

                // jant / böcek temizleyicisi: fren tozuyla tepkimeye girince morarır
                Over(col, a, half3(0.42, 0.08, 0.55), saturate(S.w) * saturate(A.y * 2.0) * 0.85);

                // köpük
                half gFoam = smoothstep(0.04, 0.45, foamV + (fbm(pc * 16.0) - 0.5) * 0.35 * saturate(foamV * 5.0));
                // dantel gibi delikli köpük: köpük inceldikçe delikler büyür, dikey yüzeylerde aşağı akan izler
                float2 lp = pp * 20.0;
                lp.y *= lerp(1.0, 0.35, saturate(1.0 - abs(nC.y)));
                float lace = cell(lp + float2(0, fbm(pc * 3.0) * 1.5)).x + (vn(pc * 30.0) - 0.5) * 0.15;
                half holeT = lerp(0.18, 0.7, saturate(foamV * 1.4));
                half laceMask = smoothstep(holeT + 0.06, holeT - 0.06, lace);
                half drip = smoothstep(0.55, 0.85, vn(float3(pc.x * 22.0, pc.y * 2.5, pc.z * 22.0))) * saturate(1.0 - abs(nC.y)) * saturate(foamV * 3.0);
                gFoam *= saturate(lerp(laceMask, 1.0, saturate(foamV - 0.9) * 2.0) + drip * 0.8);
                half bub = cell(pp * 75.0).x;
                Over(col, a, half3(0.93, 0.95, 0.97) * (0.78 + 0.3 * bub), gFoam * 0.97);

                // su damlaları ve cila parlaklığı
                float2 cl = cell(pp * 26.0);
                half dropR = 0.16 + 0.24 * cl.y;
                half drop = smoothstep(dropR, dropR - 0.07, cl.x) * step(0.22, cl.y) * smoothstep(0.03, 0.28, wet) * (1.0 - gFoam);
                half gloss = max(max(max(wet * 0.9, waxV * 0.88), drop), sapGloss);

                if (a < 0.004 && gloss < 0.03) discard;

                half layerS = lerp(0.12, 0.45, wet);
                layerS = lerp(layerS, 0.35, gFoam);
                half smooth = lerp(gloss > 0.0 ? lerp(0.9, 0.98, drop) : 0.0, layerS, saturate(a * 1.6));
                half specK = saturate(max(gloss, a));

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = nW;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fogCoord;
                inputData.bakedGI = SampleSH(nW);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = a > 0.001 ? col / a : half3(0, 0, 0);
                sd.alpha = a;
                sd.metallic = 0;
                sd.specular = half3(0, 0, 0);
                sd.smoothness = smooth;
                sd.normalTS = half3(0, 0, 1);
                sd.occlusion = 1;
                sd.emission = 0;

                half4 c = UniversalFragmentPBR(inputData, sd);
                c.rgb *= lerp(1.0, specK, step(a, 0.004));
                c.rgb = MixFog(c.rgb, i.fogCoord);
                return half4(c.rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
