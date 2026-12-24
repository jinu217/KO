Shader "KO/BossPixelSlash"
{
 Properties {
  _MainTex ("Original slash sheet", 2D) = "white" {}
  _Color ("Tint", Color) = (1,1,1,1)
  _CellRect ("Current sheet cell", Vector) = (0,0,1,1)
  _PixelsPerUnit ("World pixel density", Float) = 16
 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off Lighting Off ZWrite Off
  Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _MainTex; float4 _MainTex_TexelSize, _CellRect; fixed4 _Color; float _PixelsPerUnit;
   struct Input {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct Output {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float2 world:TEXCOORD1;fixed4 color:COLOR;};
   Output vert(Input v){Output o;o.vertex=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xy;o.uv=v.uv;o.color=v.color*_Color;return o;}
   fixed4 frag(Output i):SV_Target {
    // Re-rasterize after warping/rotation. Texture point sampling by itself leaves
    // diagonally stretched source pixels; this shares one sample per square cell.
    float ppu=max(1,_PixelsPerUnit);
    float2 sampleWorld=(floor(i.world*ppu)+.5)/ppu;
    float2 delta=sampleWorld-i.world,dx=ddx(i.world),dy=ddy(i.world);
    float determinant=dx.x*dy.y-dx.y*dy.x;
    float inverse=abs(determinant)>1e-10?1/determinant:0;
    float2 screenOffset=float2(delta.x*dy.y-delta.y*dy.x,dx.x*delta.y-dx.y*delta.x)*inverse;
    float2 uv=i.uv+ddx(i.uv)*screenOffset.x+ddy(i.uv)*screenOffset.y;
    clip(uv-_CellRect.xy);clip(_CellRect.xy+_CellRect.zw-uv);
    uv=(floor(uv*_MainTex_TexelSize.zw)+.5)*_MainTex_TexelSize.xy;
    fixed4 ink=tex2Dlod(_MainTex,float4(uv,0,0));
    clip(ink.a-.5);
    return fixed4(ink.rgb*i.color.rgb,round(i.color.a*8)/8);
   }
   ENDCG
  }
 }
}
