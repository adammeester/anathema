// Fog of war shading, used by Scripts/Combat/FogOfWar.cs in three draws with different blend states (set per material):
//   1. the shade disc writes the full darkness into the framebuffer's alpha channel (ColorMask A);
//   2. each viewer's sight fan lowers it with BlendOp Min, by how visible each spot is (vertex alpha: 1 seen, 0 not),
//      so overlapping teammates' sight unites and the feathered rims and penumbras give soft edges;
//   3. the shade disc darkens the colour by what is left in alpha (Blend DstAlpha OneMinusDstAlpha, ColorMask RGB).
// Every pass outputs (_Color.rgb, _Strength * (1 - vertex alpha)).
Shader "Anathema/FogOfWar"
{
    Properties
    {
        _Color ("Shade colour", Color) = (0.01, 0.01, 0.03, 1)
        _Strength ("Darkness", Range(0, 1)) = 0.6
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 0
        [Enum(UnityEngine.Rendering.BlendOp)] _BlendOp ("Blend op", Float) = 0
        _ColorMask ("Color mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            BlendOp [_BlendOp]
            ColorMask [_ColorMask]
            ZWrite Off
            ZTest LEqual
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            half _Strength;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return fixed4(_Color.rgb, _Strength * (1 - i.color.a));
            }
            ENDCG
        }
    }
}
