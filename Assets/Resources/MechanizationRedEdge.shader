Shader "UI/MechanizationRedEdge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Progress ("Mechanization", Range(0,1)) = 0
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
            float _Progress;
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float2 p=abs(i.uv*2-1);
                // Rounded rectangular contours soften all four inner corners.
                float edge=pow(pow(p.x,8)+pow(p.y,8),.125);
                // A wide feather removes the visible inside/outside seam.
                // At full mechanization it still reaches the center at full alpha.
                float midpoint=lerp(1.075,-.55,saturate(_Progress));
                float t=saturate((edge-midpoint+.55)/1.1);
                float mask=t*t*t*(t*(t*6-15)+10);
                fixed4 result=i.color;
                result.a*=mask*smoothstep(0,.2,_Progress);
                return result;
            }
            ENDCG
        }
    }
}
