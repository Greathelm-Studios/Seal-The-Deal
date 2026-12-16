Shader "Close the Deal/Animated/Lobby Screen"
{
    Properties
    {
        [Header(Panel)]
        _Deep("Screen colour at rest, behind the text", Color) = (0.94, 0.97, 0.99, 1)
        _Glow("Colour of the waves, bubbles, title bar and edge line", Color) = (0.25, 0.8, 1.0, 1)
        _Centre("Centre of the screen face in the model's own space, metres (x, y)", Vector) = (0, 0, 0, 0)
        _Size("Width and height of the screen face, metres (x, y)", Vector) = (1, 1, 0, 0)
        _Header("Glass title bar across the top, fraction of the height; 0 = none", Range(0, 0.6)) = 0
        _Band("Solid colour band across the foot, fraction of the height; 0 = none", Range(0, 0.6)) = 0
        _BandColor("Band colour", Color) = (0.1, 0.2, 0.5, 1)
        [Header(Motion)]
        _WaveSpeed("Wave drift, metres per second; higher = faster", Range(0, 1)) = 0.18
        _WaveHeight("How far up the screen the waves reach, fraction of its height", Range(0, 1)) = 0.42
        _Bubbles("Bubble brightness, fraction; 0 = none", Range(0, 1)) = 0.2
        _SheenSeconds("Seconds between glass sheen sweeps; higher = rarer", Range(2, 30)) = 9
        _Sheen("Sheen brightness, fraction; 0 = none", Range(0, 0.5)) = 0.14
    }
    SubShader
    {
        // Batching would merge meshes and lose each sign's own space, which the pattern is drawn in.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" "DisableBatching"="True" }
        Pass
        {
            Name "LobbyScreen"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _Glow;
                float4 _Centre;
                float4 _Size;
                float _WaveSpeed;
                float _WaveHeight;
                float _Bubbles;
                float _SheenSeconds;
                float _Sheen;
                float _Header;
                float _Band;
                half4 _BandColor;
            CBUFFER_END
            // Bubble cells per metre, the width of the lit edge in metres, and the pixel pitch of the panel in metres.
            static const float BubbleCells = 5.0, EdgeWidth = 0.02, PixelPitch = 0.012, InkGain = 1.8;
            static const int Waves = 3;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 metres : TEXCOORD0; float facing : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.metres = input.positionOS.xy - _Centre.xy;
                // Only the front and back faces are screen; the edges of the slab stay dark.
                output.facing = abs(input.normalOS.z);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 m = input.metres;
                float2 uv = m / _Size.xy + 0.5;
                float t = _Time.y;

                // Layered translucent waves rising from the foot of the screen.
                float water = 0, crest = 0;
                for (int i = 0; i < Waves; i++)
                {
                    float k = i + 1.0;
                    float level = _WaveHeight * (1.0 - 0.28 * i);
                    float y = level + 0.06 * sin(m.x * (1.6 + 0.9 * k) + t * _WaveSpeed * (4.0 + 2.0 * k) + k * 1.7)
                                    + 0.03 * sin(m.x * (4.1 + k) - t * _WaveSpeed * 6.0 + k);
                    float d = uv.y - y;
                    float soft = max(fwidth(d), 0.004);
                    water += (1 - smoothstep(-soft, soft, d)) * (0.055 + 0.03 * i);
                    crest += (1 - smoothstep(0, soft * 2 + 0.012, abs(d))) * 0.22;
                }

                // Bubbles drifting up, one per cell, each with its own size and speed.
                float2 p = m * BubbleCells;
                float column = floor(p.x);
                p.y -= t * (0.25 + 0.5 * Hash(float2(column, 3.0)));
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5 - (float2(Hash(cell), Hash(cell + 7.3)) - 0.5) * 0.5;
                float radius = 0.08 + 0.16 * Hash(cell + 2.1);
                float ring = 1 - smoothstep(0.0, 0.035, abs(length(f) - radius));
                float bubbles = ring * step(0.55, Hash(cell + 11.0)) * _Bubbles * smoothstep(1.0, 0.2, uv.y);

                // A diagonal glass sheen that sweeps across now and then.
                float sweep = frac(t / _SheenSeconds) * 3.0 - 1.0;
                float band = uv.x + uv.y * 0.35 - sweep;
                float sheen = exp(-band * band * 60.0) * _Sheen;

                // Lit inner edge and a soft top-down gloss.
                float2 toEdge = _Size.xy * 0.5 - abs(m);
                float edgeDistance = min(toEdge.x, toEdge.y);
                float edge = 1 - smoothstep(0, EdgeWidth, edgeDistance);
                float gloss = smoothstep(0.55, 1.0, uv.y) * 0.08;

                // Fine panel pixels, faded out at distance so they do not shimmer.
                float2 pixel = abs(frac(m / PixelPitch) - 0.5);
                float lines = smoothstep(0.42, 0.5, max(pixel.x, pixel.y));
                lines *= 1 - saturate(fwidth(m.x) / PixelPitch * 2.0);

                // A glossy title bar: brighter towards its top, with a hard highlight across its upper half.
                float barFrom = 1 - _Header;
                float inBar = step(barFrom, uv.y) * step(0.001, _Header);
                float barUp = saturate((uv.y - barFrom) / max(_Header, 0.001));
                float bar = inBar * (0.05 + 0.07 * barUp + 0.05 * step(0.55, barUp));
                bubbles *= 1 - inBar;

                // Mixed towards the glow colour, not added, so the same screen works on a white panel and a dark one.
                float ink = saturate((water + crest * 0.5 + bubbles + edge * 0.8 + bar) * InkGain);
                half3 colour = lerp(_Deep.rgb, _Glow.rgb, ink) + gloss + sheen;
                // The band keeps a soft gloss across its top so it reads as part of the same glass.
                float inBand = step(uv.y, _Band) * step(0.001, _Band);
                colour = lerp(colour, _BandColor.rgb * (1.0 + 0.25 * saturate(uv.y / max(_Band, 0.001))) + sheen, inBand);
                colour *= 1 - lines * 0.08;
                colour = lerp(_Deep.rgb * 0.6, colour, step(0.5, input.facing));
                return half4(MixFog(colour, input.fog), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
