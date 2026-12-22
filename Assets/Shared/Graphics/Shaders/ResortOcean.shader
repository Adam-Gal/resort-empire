Shader "ResortEmpire/DetailedOcean"
{
    Properties
    {
        [PerRendererData] _MainTex("Tile",2D)="white"{}
        _DiamondMask("Diamond",2D)="white"{}
        _WaveSurface("Repeating painterly wave detail",2D)="gray"{}
        _DeepColor("Deep water",Color)=(0.015,0.44,0.57,1)
        _ShallowColor("Shallow water",Color)=(0.23,0.78,0.72,1)
        _Depth("Depth (0 shallow, 1 open sea)",Range(0,1))=1
        _WaveScale("Wave and ripple size (1 = original art scale)",Range(0.5,4))=2
        [Header(Motion)]
        _DriftSpeed("Wave drift speed (wave units/s)",Range(0,0.5))=0.16
        _CrossLayer("Counter-drifting second layer",Range(0,0.6))=0.38
        _WarpStrength("Ripple distortion (world units)",Range(0,0.3))=0.12
        _WarpSpeed("Ripple distortion speed",Range(0,2))=0.8
        _Sparkle("Crest sparkle",Range(0,1))=0.35
        [Header(Swell)]
        _SwellHeight("Swell height (shading and travel)",Range(0,1))=0.6
        _SwellLength("Swell wavelength (world units)",Range(2,20))=8
        _SwellSpeed("Swell speed (rad/s)",Range(0,3))=1.1
        _Variation("Calm and choppy patches",Range(0,1))=0.6
        _Whitecaps("Whitecaps on swell crests",Range(0,1))=0.6
        [Header(Large scale)]
        _CloudShadows("Drifting cloud shadows",Range(0,1))=0.5
        _ColorVariation("Colour patches (breaks repetition)",Range(0,1))=0.5
        _FarBoost("Zoomed-out look (swell fades, patches grow)",Range(0,1))=0.7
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
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_DiamondMask); SAMPLER(sampler_DiamondMask);
            TEXTURE2D(_WaveSurface); SAMPLER(sampler_WaveSurface);
            CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor, _ShallowColor;
            half _Depth;
            float _DriftSpeed, _WarpStrength, _WarpSpeed;
            half _CrossLayer, _Sparkle;
            float _SwellHeight, _SwellLength, _SwellSpeed;
            half _Variation, _Whitecaps;
            half _CloudShadows, _ColorVariation, _FarBoost;
            float _WaveScale;
            CBUFFER_END
            struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float4 uvWorld:TEXCOORD0;   // xy tile uv, zw world position
                float4 ripples:TEXCOORD1;   // xy layer A coordinates, zw layer B coordinates
                half4 large:TEXCOORD2;      // x swell (-1..1), y wave group (0..1), z cloud shadow, w colour tint
                half3 waveMean:TEXCOORD3;
            };
            // Cheap ALU value noise (no texture): smooth, 0..1 and never repeating,
            // used for everything large-scale so nothing lines up into a grid.
            float Hash(float2 q)
            {
                float3 h=frac(float3(q.xyx)*.1031);
                h+=dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }
            float Noise(float2 q)
            {
                float2 i=floor(q),f=frac(q);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }
            // Everything that changes slowly across the map is evaluated once per tile
            // corner (a tile is 1 world unit wide; the slowest of these patterns spans
            // 7-60 units) and interpolated, so the pixel shader only samples and blends.
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world=TransformObjectToWorld(input.positionOS);
                output.positionCS=TransformWorldToHClip(world);
                float2 p=world.xy;
                output.uvWorld=float4(input.uv,p);
                // Average colour of the wave art (smallest mip): pivot for restoring
                // contrast after the two layers are blended.
                output.waveMean=SAMPLE_TEXTURE2D_LOD(_WaveSurface,sampler_WaveSurface,float2(.5,.5),16).rgb;
                float t=_Time.y;
                const float2 wind=float2(.819,.574);

                // --- Large-scale, non-repeating structure ---
                // A wide, static warp of the sampling coordinates: locally the art is
                // only slightly stretched, but its 14x9 repeat no longer lines up.
                float2 macro=float2(Noise(p*.033),Noise(p*.033+float2(41.7,13.1)));
                float2 macroWarp=(macro-.5)*4;
                // Wave groups: where the swell is high and the water choppy.
                float group=Noise(p*.045+wind*t*.035+float2(7.3,2.9));
                float chop=lerp(1-_Variation*.6,1+_Variation*.6,group);

                // --- Swell: four trains spread around the wind, different lengths and
                // speeds, amplitude carried by the wave groups. Never a regular stripe.
                // Waves and ripples live in "wave space": world scaled by _WaveScale, so
                // one knob makes all of them (and their travel) bigger together.
                float2 q=p/_WaveScale;
                float k=6.2831853/_SwellLength;
                float2 ps=q+macroWarp*.6;
                float ph0=dot(ps,float2(.819,.574))*k       -t*_SwellSpeed;
                float ph1=dot(ps,float2(.978,.208))*k*1.47  -t*_SwellSpeed*1.21+1.7;
                float ph2=dot(ps,float2(.485,.875))*k*.71   -t*_SwellSpeed*.84+4.1;
                float ph3=dot(ps,float2(.951,-.309))*k*2.13 -t*_SwellSpeed*1.46+.6;
                float env=lerp(.35,1.35,group);
                float swell=(sin(ph0)*.38+sin(ph1)*.27+sin(ph2)*.22+sin(ph3)*.13)*env*1.4; // ~-1..1
                // Gerstner-style sideways shift: wave art bunches up on the crests and
                // stretches in the troughs, so the swell visibly travels.
                float amp=_SwellHeight*_SwellLength*.03*env;
                float2 swellShift=(float2(.819,.574)*cos(ph0)*.38+float2(.978,.208)*cos(ph1)*.27
                                  +float2(.485,.875)*cos(ph2)*.22+float2(.951,-.309)*cos(ph3)*.13)*amp;

                // --- Ripples: small, fast distortion plus the two drifting layers ---
                float ws=t*_WarpSpeed;
                float2 warp=float2(sin(q.y*.83+ws)+sin(q.x*.41+q.y*.57-ws*.73),
                                   cos(q.x*.67-ws*.91)+cos(q.x*.29-q.y*.71+ws*.62))*(.5*_WarpStrength*chop)+swellShift;
                float2 drift=t*_DriftSpeed*float2(.89,.46);
                // Second layer: finer, turned by ~21 degrees and counter-drifting, so the
                // repeats of the two layers never coincide.
                float2 pb=float2(q.x*.934-q.y*.358,q.x*.358+q.y*.934)-macroWarp*.7;
                output.ripples=float4(q+macroWarp+warp+drift,
                                      pb*1.31-warp*.6+drift*float2(-1.15,.7)+float2(5.3,2.1));

                // Soft cloud shadows drifting with the wind: big, slow, always moving.
                float cloud=Noise(p*.05-wind*t*.05)*.62+Noise(p*.13-wind*t*.065+float2(17.3,5.1))*.38;
                output.large=half4(swell,group,smoothstep(.5,.8,cloud),(macro.x-.5)*2);
                return output;
            }
            half3 OceanRipples(float2 world)
            {
                // Periodic C1 crossfade: each raw-image boundary has zero weight.
                // No clamped out-of-bounds sampling and no mirrored baked lighting.
                // Callers move "world" over time; the weights only depend on frac(uv),
                // so that stays seamless.
                float2 uv=world/float2(14,9)+float2(.173,.317);
                float2 dx=ddx(uv),dy=ddy(uv);
                float2 a=frac(uv),b=frac(uv+.5);
                // (4a(1-a))^2: same zero-weight, zero-slope edges as sin^2(pi*a),
                // without the transcendental.
                float2 w=4*a*(1-a);w*=w;
                half3 aa=SAMPLE_TEXTURE2D_GRAD(_WaveSurface,sampler_WaveSurface,a,dx,dy).rgb;
                half3 ba=SAMPLE_TEXTURE2D_GRAD(_WaveSurface,sampler_WaveSurface,float2(b.x,a.y),dx,dy).rgb;
                half3 ab=SAMPLE_TEXTURE2D_GRAD(_WaveSurface,sampler_WaveSurface,float2(a.x,b.y),dx,dy).rgb;
                half3 bb=SAMPLE_TEXTURE2D_GRAD(_WaveSurface,sampler_WaveSurface,b,dx,dy).rgb;
                return lerp(lerp(bb,ab,w.x),lerp(ba,aa,w.x),w.y);
            }
            half4 Frag(Varyings input):SV_Target
            {
                float2 uv=input.uvWorld.xy;
                clip(1-abs(uv.x*2-1)-abs(uv.y*2-1)+.00001);
                // Uniform open-sea depth; no island-centred gradient.
                half depth=_Depth;
                // Individual water tiles provide the base. A seamless repeating
                // material adds organic waves across cells, rather than cell outlines.
                half3 tile=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                // How zoomed out we are (world units per screen pixel), 0 near .. 1 far.
                half far=saturate((abs(ddx(input.uvWorld.z))-.016)/.03)*_FarBoost;
                half swell=input.large.x, group=input.large.y;
                half swellCrest=smoothstep(.15,.9,swell);
                half patch=lerp(.5,group,_Variation);

                half3 layerA=OceanRipples(input.ripples.xy);
                half3 layerB=OceanRipples(input.ripples.zw);
                half3 ripples=lerp(layerA,layerB,_CrossLayer);
                // Blending two uncorrelated layers flattens contrast; push it back out
                // around the art's mean colour. Choppy patches get extra contrast, calm
                // ones go glassier; far away the fine detail is toned down so the big
                // shapes carry the picture.
                half restore=rsqrt((1-_CrossLayer)*(1-_CrossLayer)+_CrossLayer*_CrossLayer)
                            *lerp(1,lerp(.85,1.2,group),_Variation)*lerp(1,.78,far);
                ripples=input.waveMean+(ripples-input.waveMean)*restore;
                // Crest glints only where bright crests of both layers meet; on swell
                // crests in choppy water the threshold drops: whitecaps.
                half capBoost=swellCrest*patch*_Whitecaps;
                half crestA=saturate((max(layerA.r,max(layerA.g,layerA.b))-.80+capBoost*.12)*5);
                half crestB=saturate((max(layerB.r,max(layerB.g,layerB.b))-.74+capBoost*.12)*4);
                half glint=saturate(crestA*crestB*(_Sparkle*(.5+patch)+capBoost*1.2));
                half bright=saturate((max(ripples.r,max(ripples.g,ripples.b))-.65)/.35);
                ripples=lerp(ripples,lerp(ripples,tile,.60),bright*.45);
                half3 sea=lerp(tile,ripples,.87)*lerp(1.03,.88,depth);
                half3 water=lerp(sea,_ShallowColor.rgb,.10*(1-depth));

                // Broad colour patches, like changing depth: a touch greener or bluer.
                water*=1+input.large.w*_ColorVariation*half3(-.05,.015,.05);
                // Swell shading: crests catch the light (brighter, turquoise), troughs
                // dim a little. Zoomed out, any swell reads as stripes, so it fades
                // there and the round shapes below carry the motion instead.
                half nearOnly=1-far*.85;
                water*=1+swell*_SwellHeight*.13*nearOnly;
                water=lerp(water,_ShallowColor.rgb*1.1,swellCrest*_SwellHeight*.24*nearOnly);
                // Wave groups: rounded brighter and darker areas travelling with the
                // wind (~0.8 units/s), clearly visible from far away.
                water*=1+(group-.5)*lerp(.08,.2,far);
                water*=1-input.large.z*_CloudShadows*lerp(.2,.3,far);
                water=lerp(water,half3(.96,1,.98),glint);
                // Water cells are full diamonds. Exact clipping above owns coverage;
                // mipmapped sprite alpha must not open gaps at distant zoom levels.
                return half4(water,1);
            }
            ENDHLSL
        }
    }
}
