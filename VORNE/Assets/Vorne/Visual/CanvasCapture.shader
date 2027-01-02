Shader "Hidden/Vorne/CanvasCapture"
{
    Properties
    {
        _MainTex("Source",2D)="white"{}
        _Color("Colour",Vector)=(1,1,1,1)
        _FontAlpha("Glyph",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct Attributes { float4 position:POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            float4 _Color;
            float _FontAlpha;
            Texture2D _MainTex;
            SamplerState sampler_MainTex;
            Output Vert(Attributes v)
            {
                Output o;
                o.position=float4(v.position.xy,.5,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.position.y=-o.position.y;
                #endif
                o.uv=v.uv;o.tint=v.tint*_Color;
                o.tint.rgb=SRGBToLinear(o.tint.rgb);
                return o;
            }
            float4 Frag(Output i):SV_Target
            {
                float4 c=_MainTex.Sample(sampler_MainTex,i.uv);
                c.rgb=lerp(c.rgb,float3(1,1,1),_FontAlpha);
                return i.tint*c;
            }
            ENDHLSL
        }
    }
}
