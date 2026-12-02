// Soft particles for the arena atmosphere (ArenaAtmosphere): drifting ground smoke, embers, ash, spores, snow.
// One shader for both looks: alpha-blended (smoke, snow: SrcAlpha/OneMinusSrcAlpha) or additive (embers, spores:
// SrcAlpha/One), picked by the blend factors the script sets. Tinted by the particle's vertex colour. Unaffected by scene fog, so additive motes don't turn grey.
Shader "Anathema/AtmosphereParticle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5  // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10 // OneMinusSrcAlpha
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off
            Lighting Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Additive looks use SrcAlpha/One, so alpha fades them as well.
                return tex2D(_MainTex, i.uv) * i.color;
            }
            ENDCG
        }
    }
}
