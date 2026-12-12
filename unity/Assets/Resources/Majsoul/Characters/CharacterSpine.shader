Shader "YunJian/CharacterSpine" {
 Properties { _MainTex("Texture",2D)="white"{} _SrcBlend("Source",Float)=1 _DstBlend("Destination",Float)=10 _PMA("PMA input",Float)=0 _WorldSpace("World space",Float)=0 _ZTest("Depth test",Float)=8 _MainAlpha("Animated opacity",Float)=1
  _CharacterMaskTex("Lobby canvas mask",2D)="white"{} _CharacterMaskEnabled("Lobby canvas mask enabled",Float)=0
  _CharacterMaskRect("Lobby canvas mask centre and size",Vector)=(0,0,1,1)
 }
 SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent"} Cull Off ZWrite Off ZTest [_ZTest] Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
  Pass { CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex,_CharacterMaskTex;float _PMA,_WorldSpace,_MainAlpha,_CharacterMaskEnabled;float4 _CharacterMaskRect;float4x4 _CharacterProjection;
   struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float3 dark:TEXCOORD1;};
   struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float3 dark:TEXCOORD1;float2 canvasPos:TEXCOORD2;};
   v2f vert(appdata v){v2f o;o.vertex=_WorldSpace>.5?UnityObjectToClipPos(v.vertex):mul(_CharacterProjection,v.vertex);o.uv=v.uv;o.color=v.color;o.dark=v.dark;o.canvasPos=v.vertex.xy;return o;}
   fixed4 frag(v2f i):SV_Target {
    fixed4 c=tex2D(_MainTex,i.uv);
    if(_PMA>.5&&c.a>.0001)c.rgb/=c.a;
    c.rgb=c.rgb*i.color.rgb+(1-c.rgb)*i.dark;
    c.a*=i.color.a*saturate(_MainAlpha);c.rgb*=c.a;
    if(_CharacterMaskEnabled>.5){
     float2 maskUV=(i.canvasPos-_CharacterMaskRect.xy)/_CharacterMaskRect.zw+.5;
     c*=any(maskUV<0)||any(maskUV>1)?0:tex2D(_CharacterMaskTex,maskUV).a;
    }
    return c;
   }
  ENDCG }
 }
}
