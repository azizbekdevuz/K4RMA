Shader "K4RMA/Guard/GroundRupture"
{
    Properties
    {
        [PerRendererData] _MainTex ("Rupture sprite", 2D) = "white" {}
        _ArenaBounds ("Arena bounds (left, floor, right, top)", Vector) = (-10000,0,10000,10000)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _ArenaBounds;
            CBUFFER_END
            struct Input { float3 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position : SV_POSITION; float2 world : TEXCOORD0; float2 uv : TEXCOORD1; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SetUpSpriteInstanceProperties();
                Output o = (Output)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(UnityFlipSprite(v.position, unity_SpriteProps.xy));
                o.position = TransformWorldToHClip(world);
                o.world = world.xy;
                o.uv = v.uv;
                o.color = v.color * unity_SpriteColor;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                clip(min(i.world - _ArenaBounds.xy, _ArenaBounds.zw - i.world));
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
            }
            ENDHLSL
        }
    }
}
