Shader "UI/BpmPulseGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Expansion ("Heartbeat expansion", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            float _Expansion;
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float2 p=abs(i.uv*2-1);
                float edge=pow(pow(p.x,8)+pow(p.y,8),.125);
                // The dim base never pulses. Only the broad inner shoulder moves.
                float resting=smoothstep(.58,1,edge);
                float inner=lerp(.68,.22,saturate(_Expansion));
                float expanding=smoothstep(inner,1,edge);
                fixed4 result=i.color;
                result.a*=.6*resting+.4*expanding;
                return result;
            }
            ENDCG
        }
    }
}
