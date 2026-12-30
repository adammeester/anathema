// The marked ground of a crowd's small attacks (SiegeHazard). Drawn like any flat colour, but every spot on the floor only once,
// however many marks lie on it: ten swarmers round a hero leave one even red patch instead of a solid one that hides the marks
// worth dodging. Needs the stencil buffer that comes with the camera's depth. `_Bit`: one bit of it for each layer drawn this way.
Shader "Anathema/SiegeMark"
{
    Properties
    {
        [IntRange] _Bit ("Stencil bit", Range(1, 128)) = 64
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Lighting Off
            Stencil
            {
                Ref [_Bit]
                ReadMask [_Bit]
                WriteMask [_Bit]
                Comp NotEqual
                Pass Replace
            }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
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
                return i.color;
            }
            ENDCG
        }
    }
}
