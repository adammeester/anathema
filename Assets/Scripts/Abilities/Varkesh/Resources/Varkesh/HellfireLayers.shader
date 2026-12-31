Shader "Varkesh/Hellfire"
{
    Properties
    {
        _MainTex("Flame atlas",2D)="black" {}
        _Frame("Frame",Float)=0
        _Heat("Intensity",Float)=1.14
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            ColorMask RGB
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Frame, _Heat;
            struct Output { float4 p:SV_POSITION; float3 uv:TEXCOORD0; };
            Output vert(float4 v:POSITION,float2 uv:TEXCOORD0,float2 layer:TEXCOORD1)
            {
                Output o;
                float a=layer.x*1.04719755+.14*sin(.27*(_Frame+102)+layer.x);
                v.xy=float2(-sin(a),cos(a))*v.y;
                o.p=UnityObjectToClipPos(v);
                o.uv=float3(uv,layer.x*21);
                return o;
            }
            half3 fire(float2 uv, float frame)
            {
                float cell=fmod(frame,64);
                float2 offset=float2(fmod(cell,8),7-floor(cell/8));
                return tex2D(_MainTex,offset*.125+float2(.000325,.0005)+uv*float2(.12435,.124)).rgb;
            }
            half4 frag(Output i):SV_Target
            {
                float f=_Frame+i.uv.z;
                return half4(lerp(fire(i.uv.xy,floor(f)),fire(i.uv.xy,floor(f)+1),frac(f))*_Heat,1);
            }
            ENDCG
        }
    }
}
