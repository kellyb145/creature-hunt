// The color in each corner under one soft light, with a highlight and a bright rim that grow with the gloss in the color's
// alpha. Everything the game draws in the room shares it, so that much of it is drawn in one go. It has no textures and uses
// no lights of the scene, which keeps it cheap on an older iPad.
//
// The light comes from beside the iPad and goes along with it, so a creature's face is never in the dark. An alpha of 0 is a
// soft shadow on the floor: it lets the room show through, and red says how dark it is.
Shader "CreatureHunt/Soft"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            // What is solid comes out with an alpha of 1 and covers all behind it.
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                half4 normalAndDark : TEXCOORD0;
                float3 toEye : TEXCOORD1;
                half3 toLight : TEXCOORD2;
            };

            // Up and to the left of whoever looks, and a little behind them.
            float3 LightDirection()
            {
                float3 back = UNITY_MATRIX_V[2].xyz;
                float2 level = dot(back.xz, back.xz) > 0.01 ? back.xz : -UNITY_MATRIX_V[1].xz;
                level = normalize(level);
                float3 right = float3(-level.y, 0, level.x);
                return normalize(float3(level.x, 0, level.y) * 0.62 + float3(0, 0.85, 0) - right * 0.5);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                // The light is added up in even steps of light, and the colors are stored in even steps for the eye.
                o.color = half4(pow(v.color.rgb, 2.2), v.color.a);
                o.normalAndDark = half4(UnityObjectToWorldNormal(v.normal), v.color.r);
                o.toEye = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, v.vertex).xyz;
                o.toLight = LightDirection();
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half3 normal = normalize(i.normalAndDark.xyz);
                half3 toEye = normalize(i.toEye);
                half3 color = i.color.rgb;
                half gloss = i.color.a;

                half sun = max(dot(normal, i.toLight) * 0.72 + 0.28, 0);
                half edge = 1 - saturate(dot(normal, toEye));
                half edge2 = edge * edge;
                half3 around = lerp(half3(0.62, 0.46, 0.36), half3(0.86, 0.9, 1), normal.y * 0.5 + 0.5);
                half3 light = color * (around * 0.5 + half3(1.05, 0.98, 0.88) * sun);
                light += color * (color * 0.22 + gloss * gloss * 0.55) * edge2;
                float shine = saturate(dot(normal, normalize(i.toLight + toEye)));
                light += lerp(0.05, 0.9, gloss * gloss) * pow(shine, lerp(12.0, 190.0, gloss));
                light += lerp(0.08, 0.3, gloss) * edge2 * edge2;
                light /= 1 + light * 0.12;
                #ifdef UNITY_COLORSPACE_GAMMA
                light = pow(light, 1 / 2.2);
                #endif

                half dark = i.normalAndDark.w;
                half4 shadow = half4(half3(0.42, 0.29, 0.2) * dark, dark);
                return gloss < 0.02 ? shadow : half4(light, 1);
            }
            ENDCG
        }
    }
}
