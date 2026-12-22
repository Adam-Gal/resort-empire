Shader "ResortEmpire/TerrainSeamless"
{
    Properties
    {
        [PerRendererData] _MainTex("Tile",2D)="white"{}
        _DiamondMask("Shared diamond coverage",2D)="white"{}
        _Color("Tint",Color)=(1,1,1,1)
        _GrassSurface("Continuous grass detail",2D)="gray"{}
        _DetailStrength("Grass detail strength",Range(0,1))=0
        [Header(Shore foam)]
        [Toggle(_SHORE_FOAM)] _ShoreFoam("Animated shore foam (sand tiles need mipmaps)",Float)=0
        _FoamColor("Foam colour",Color)=(1,1,0.97,0.92)
        _FoamSpeed("Lapping waves per second",Range(0,1))=0.16
        _FoamRunup("Run-up onto the sand",Range(0,1))=0.5
        _WetSand("Wet sand darkening",Range(0,0.5))=0.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ _SHORE_FOAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_DiamondMask); SAMPLER(sampler_DiamondMask);
            TEXTURE2D(_GrassSurface); SAMPLER(sampler_GrassSurface);
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _DetailStrength;
            half4 _FoamColor;
            half _FoamSpeed, _FoamRunup, _WetSand;
            CBUFFER_END
            // Blurred "how much sand is around here" from the sand alpha mips,
            // divided by the equally blurred diamond so tile borders read as sand,
            // not as false coast. 1 inland, ~0.5 on the coastline, 0 out at sea.
            half Land(float2 uv,float lod)
            {
                half a=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv,lod).a;
                half c=SAMPLE_TEXTURE2D_LOD(_DiamondMask,sampler_DiamondMask,uv,lod).a;
                return saturate(a/max(c,.05));
            }
            half4 ShoreFoam(half4 col,float2 uv,float2 w)
            {
                // Signed distance to the coast in units of the foam reach (~40 texels,
                // ~0.16 world units): 0 on the coastline, +1 out at sea, -1 inland.
                half s=1-2*Land(uv,5);
                // Waves arrive at different moments along the coast.
                float along=sin(w.x*.93+w.y*1.37)*1.3+sin(w.x*.41-w.y*.87)*.9;
                float cycle=frac(_Time.y*_FoamSpeed+along*.16);
                // A wave rolls in (35% of the cycle), runs up the sand, then slides back.
                bool rolling=cycle<.35;
                half u=rolling?cycle/.35:(cycle-.35)/.65;
                half front=rolling?lerp(.8,-_FoamRunup,smoothstep(0,1,u))
                                  :lerp(-_FoamRunup,.8,smoothstep(0,1,u));
                half strength=rolling?.45+.55*u:1-u;
                // Break the foam into lacy, slowly shifting clumps.
                half lace=.6+.4*sin(w.x*11.3+sin(w.y*7.9+_Time.y*.6)*1.7)*sin(w.y*13.1-w.x*3.7+_Time.y*.4);
                half crest=(1-smoothstep(0,.16+.12*(1-strength),abs(s-front)))*strength;
                // Fade out before the edge of the reach, where the field flattens to
                // "open sea" across the whole tile and would light it up as a diamond.
                crest*=1-smoothstep(.55,.85,s);
                // Thin sheet of water and foam between the front and the coastline.
                half sheet=smoothstep(front-.05,front+.05,s)*(1-smoothstep(-.02,.1,s))*.35;
                // A soft, ever-present foam ring where water meets sand.
                half rim=(1-smoothstep(0,.2,abs(s-.06)))*.5;
                half foam=saturate(crest*lace+sheet*strength+rim*(.75+.25*lace));
                // Sand the waves reach is darker, most just after the run-up.
                half wetAmt=rolling?lerp(.4,1,u):lerp(1,.4,u);
                half wet=smoothstep(-_FoamRunup-.12,-_FoamRunup+.1,s)*wetAmt*col.a;
                col.rgb*=1-_WetSand*wet;
                half fa=foam*_FoamColor.a;
                half outA=fa+col.a*(1-fa);
                col.rgb=(_FoamColor.rgb*fa+col.rgb*col.a*(1-fa))/max(outA,.0001);
                col.a=outA;
                return col;
            }
            struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; float2 world:TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS=TransformObjectToHClip(input.positionOS);
                output.uv=input.uv; output.color=input.color*_Color;
                output.world=TransformObjectToWorld(input.positionOS).xy;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                // Clip to the exact diamond. Shared edges meet without overlapping AA coverage.
                float edge=1-abs(input.uv.x*2-1)-abs(input.uv.y*2-1);
                clip(edge+.00001);
                #if defined(_SHORE_FOAM)
                // Sand tiles carry mipmaps for the foam only; the tile itself stays
                // at full resolution exactly as before.
                half4 tile=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,input.uv,0);
                #else
                half4 tile=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,input.uv);
                #endif
                half coverage=SAMPLE_TEXTURE2D_LOD(_DiamondMask,sampler_DiamondMask,input.uv,0).a;
                // Remove only the common rasterized diamond coverage, retaining transition alpha.
                tile.a=saturate(tile.a/max(coverage,.001));
                float2 ground=float2(input.world.x+2*input.world.y,-input.world.x+2*input.world.y);
                half3 grass=SAMPLE_TEXTURE2D(_GrassSurface,sampler_GrassSurface,ground/5.5).rgb;
                half detail=dot(grass,half3(.299,.587,.114));
                tile.rgb*=1+(detail-.45)*1.2*_DetailStrength;
                half4 col=tile*input.color;
                #if defined(_SHORE_FOAM)
                col=ShoreFoam(col,input.uv,input.world);
                #endif
                return col;
            }
            ENDHLSL
        }
    }
}
