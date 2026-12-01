Shader "Hidden/K4RMA/StartupGleam"
{
    Properties { _MainTex ("Artwork", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Vertex { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Vertex input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position);
                output.uv = input.uv;
                return output;
            }
            sampler2D _MainTex;
            float _Age, _Pulse, _Opacity, _Wordmark;
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                if (_Wordmark > 0.5)
                {
                    half3 paint = tex2D(_MainTex, uv).rgb;
                    half coverage = smoothstep(0.0, 0.17, paint.r - paint.b);
                    return half4(paint, coverage);
                }
                // The framing settles gently around the center of the painted lettering.
                uv = 0.5 + (uv - 0.5) / (1.0 + 0.018 * (1.0 - exp(-_Age * 0.33)));
                float3 ink = tex2D(_MainTex, uv).rgb;
                float2 edge = abs(uv - float2(0.5, 0.5));
                float bounds = (1 - smoothstep(0.19, 0.22, edge.x)) * (1 - smoothstep(0.06, 0.10, edge.y));
                float gold = smoothstep(0.035, 0.16, ink.r - ink.b) * smoothstep(0.15, 0.52, ink.r);
                float position = frac(_Age / 3.4) * 0.66 + 0.17;
                float sweep = 1 - smoothstep(0, 0.095, abs(uv.x + (uv.y - 0.5) * 0.25 - position));
                float breath = 0.045 + 0.04 * sin(_Age * 2.1);
                ink += float3(1, 0.84, 0.48) * bounds * gold * (breath + 0.20 * sweep + 0.13 * _Pulse);
                float lowerShade = 1 - smoothstep(0.02, 0.31, uv.y);
                ink *= (1 - 0.40 * lowerShade) * lerp(0.35, 1, smoothstep(0, 0.36, _Age));
                return half4(ink, _Opacity);
            }
            ENDHLSL
        }
    }
}
