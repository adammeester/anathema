Shader "Caelith/FeatherEdge"
{
    Properties
    {
        _Intensity ("Edge brightness", Float) = 0
        _Aura ("Soft glow", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ColorMask RGB
            ZWrite Off
            Cull Off
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Intensity, _Aura;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float d = i.uv.x - 0.5;
                float3 core = float3(1,.48,.067) * (5.2 * exp(-490*d*d));
                float3 aura = float3(1,.042,.003) * (1.27 * _Aura * exp(-19*d*d));
                float3 light = (core + aura) * saturate(i.uv.y) * _Intensity;
                #ifdef UNITY_COLORSPACE_GAMMA
                light = LinearToGammaSpace(light);
                #endif
                return float4(light,0);
            }
            ENDCG
        }
    }
}
