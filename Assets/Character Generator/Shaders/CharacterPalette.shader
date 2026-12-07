// Character palette: paints a mask sheet (Art/CharacterMask.png, Art/Parts/...) with a per-character palette.
//
// Mask pixel: R = region (CharacterRegion), G = tone (CharacterTone), B = flags (bit 0 = "behind the body"), A = present.
// The palette (16 regions x 6 tones, already shaded in C#, see CharacterPalette.cs) comes from a MaterialPropertyBlock,
// so every character shares this one material and changing a colour costs nothing.
// Fixed-colour pixels (region 255) are not drawn here - the plain "Fixed" sprite layer draws them.
Shader "Character Generator/Character Palette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mask", 2D) = "black" {}
        [PerRendererData] _BehindMode ("Draw the behind-the-body pixels (1) or the others (0)", Float) = 0
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "True" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "CharacterPalette"

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            // per renderer (MaterialPropertyBlock)
            // 96 = CharacterPalette.Regions (16) x CharacterPalette.Tones (6): change the C# constants together with
            // this size, the 'region < 16' test and the 'region * 6' / 'min(tone, 5)' below.
            float4 _Palette[96]; // region * 6 + tone, linear colours
            float _BehindMode;

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // the mask is imported uncompressed, point-filtered and linear: exact byte values
                float4 m = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(m.a - 0.5);

                int region = (int)round(m.r * 255.0);
                int tone = (int)round(m.g * 255.0);
                int behind = ((int)round(m.b * 255.0)) & 1;
                clip(region < 16 ? 1 : -1);                      // 255 = fixed colour: drawn by the Fixed layer
                clip(behind == (int)round(_BehindMode) ? 1 : -1); // front / behind layer

                float4 c = _Palette[region * 6 + min(tone, 5)];
                return half4(c.rgb, c.a) * i.color;
            }
            ENDHLSL
        }
    }

    Fallback "Sprites/Default"
}
