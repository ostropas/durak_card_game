Shader "Durak/Logo Glint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _GlintColor ("Colour", Color) = (1, 0.86, 0.55, 1)
        _GlintStrength ("Strength", Float) = 3.2
        _GlintWidth ("Half of the width, in widths of the texture", Float) = 0.15
        _GlintSlant ("Lean to the right", Float) = 0.4
        _GlintAt ("Place, in widths of the texture", Float) = -1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Paint
            #include "UnityCG.cginc"

            struct Corner
            {
                float4 position : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Dot
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            half4 _GlintColor;
            half _GlintStrength;
            float _GlintWidth;
            float _GlintSlant;
            float _GlintAt;

            Dot Place(Corner corner)
            {
                Dot placed;
                placed.position = UnityObjectToClipPos(corner.position);
                placed.color = corner.color;
                placed.uv = corner.uv;
                return placed;
            }

            half4 Paint(Dot at) : SV_Target
            {
                half4 picture = tex2D(_MainTex, at.uv) * at.color;
                float away = abs(at.uv.x - at.uv.y * _GlintSlant - _GlintAt) / _GlintWidth;
                half glint = 1 - smoothstep(0, 1, away);
                // By the brightness of the picture: the dark rim and the shadow of the letters don't shine.
                picture.rgb += _GlintColor.rgb * (_GlintStrength * glint * picture.g);
                return picture;
            }
            ENDHLSL
        }
    }
}
