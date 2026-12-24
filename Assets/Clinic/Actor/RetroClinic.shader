Shader "Clinic/Retro Clinic"
{
    Properties
    {
        [MainTexture] _BaseMap("Atlas", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Grid("Virtual texture width", Range(32,2048)) = 384
        _PixelAmount("Pixel snap", Range(0,1)) = 1
        _Prefilter("Texture simplification", Range(0,1)) = 0.6
        _Levels("Palette luminance steps", Range(4,64)) = 20
        _PaletteMix("Palette strength", Range(0,1)) = .8
        _Dither("Texture-locked dither", Range(0,1)) = .18
        _Saturation("Saturation", Range(0,1.4)) = .87
        _Contrast("Contrast", Range(.7,1.5)) = 1.08
        _Facets("Facet shading", Range(0,1)) = .32
        _ShadeSteps("Light bands", Range(3,24)) = 9
        _ShadeMix("Light band strength", Range(0,1)) = .45
        _Linen("Cool neutral fabrics", Range(0,1)) = 0
        _ShadowTone("Shade tint", Color) = (.82,.91,.94,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Back ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseMap_TexelSize;
            half4 _BaseColor, _ShadowTone;
            float _Grid, _PixelAmount, _Prefilter, _Levels, _PaletteMix, _Dither;
            float _Saturation, _Contrast, _Facets, _ShadeSteps, _ShadeMix, _Linen;
        CBUFFER_END
        struct Attributes
        {
            float4 pos : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float2 uv : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half4 lightFog : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings WardVert(Attributes v)
        {
            Varyings o=(Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v,o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            VertexPositionInputs pos=GetVertexPositionInputs(v.pos.xyz);
            o.positionCS=pos.positionCS;
            o.positionWS=pos.positionWS;
            o.normalWS=TransformObjectToWorldNormal(v.normal);
            o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
            o.lightFog=half4(VertexLighting(o.positionWS,o.normalWS),ComputeFogFactor(pos.positionCS.z));
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "ClinicForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WardVert
            #pragma fragment WardFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #define _SPECULARHIGHLIGHTS_OFF 1
            half3 ClinicInk(float2 uv)
            {
                // Square texels even for non-square cloth UVs. Never snap screen space.
                float2 size=max(_BaseMap_TexelSize.zw,1.0);
                float2 grid=max(1.0,round(size*min(_Grid/size.x,1.0)));
                float2 cell=floor(uv*grid);
                float2 footprint=fwidth(uv)*grid;
                float fade=1.0-smoothstep(.55,1.45,max(footprint.x,footprint.y));
                float2 lookup=lerp(uv,(cell+.5)/grid,_PixelAmount*fade);
                // Quantized UV derivatives alone would choose unstable mips on every cell boundary.
                float2 dx=ddx(uv)*size,dy=ddy(uv)*size;
                float radius=max(1.0,(size.x/grid.x)*_Prefilter*_PixelAmount);
                float mip=.5*log2(max(radius*radius,max(dot(dx,dx),dot(dy,dy))));
                half3 rgb=SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,lookup,mip).rgb*_BaseColor.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb=LinearToSRGB(max(0.0h,rgb));
                #endif
                half gray=dot(rgb,half3(.299h,.587h,.114h));
                // Cool only neutral fabric swatches. Preserve warm badge plastic and skin.
                half chroma=max(rgb.r,max(rgb.g,rgb.b))-min(rgb.r,min(rgb.g,rgb.b));
                half fabric=_Linen*(1.0h-smoothstep(.105h,.23h,chroma))*smoothstep(.26h,.49h,gray);
                rgb=lerp(rgb,gray*half3(.864h,1.01h,1.022h),fabric);
                rgb=saturate((lerp(gray.xxx,rgb,_Saturation)-.45h)*_Contrast+.45h);
                // 2x2 ordered threshold, locked to the moving mesh.
                float2 bits=frac(cell*.5)*2;
                float threshold=(2*bits.x+3*bits.y-4*bits.x*bits.y-1.5)*.25;
                float steps=max(3.0,round(_Levels)-1);
                // A shared brightness ramp avoids green/purple specks on dark brown hair.
                float intensity=dot(rgb,float3(.299,.587,.114));
                float quant=floor(intensity*steps+.5+threshold*_Dither*fade)/steps;
                half3 paint=saturate(rgb+(quant-intensity).xxx);
                rgb=lerp(rgb,paint,_PaletteMix);
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb=SRGBToLinear(rgb);
                #endif
                return rgb;
            }
            half4 WardFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n=normalize(i.normalWS);
                float3 face=cross(ddy(i.positionWS),ddx(i.positionWS));
                face*=rsqrt(max(1e-24,dot(face,face)));
                if(dot(face,n)<0) face=-face;
                n=SafeNormalize(lerp(n,face,_Facets));
                InputData inputData=(InputData)0;
                inputData.positionWS=i.positionWS;
                inputData.positionCS=i.positionCS;
                inputData.normalWS=n;
                inputData.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    inputData.shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    inputData.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                #endif
                inputData.bakedGI=SampleSH(n);
                inputData.shadowMask=unity_ProbesOcclusion;
                inputData.vertexLighting=i.lightFog.xyz;
                SurfaceData matte=(SurfaceData)0;
                matte.albedo=1;
                matte.alpha=1;
                matte.occlusion=1;
                matte.normalTS=half3(0,0,1);
                half3 lit=max(0.0h,UniversalFragmentBlinnPhong(inputData,matte).rgb);
                // Quantize brightness only. Retain the hue of torches, alarms and overbright sources.
                float luma=max(dot(lit,float3(.2126,.7152,.0722)),.0001);
                float steps=max(3,round(_ShadeSteps));
                float band=round(sqrt(luma)*steps)/steps;
                float gain=lerp(1,band*band/luma,_ShadeMix*smoothstep(.01,.08,luma));
                half3 color=ClinicInk(i.uv)*lit*gain*lerp(_ShadowTone.rgb,half3(1,1,1),smoothstep(.06,.9,luma));
                return half4(MixFog(color,i.lightFog.w),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            float4 ShadowVertex(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p=TransformObjectToWorld(v.pos.xyz);
                float3 dir=_LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    dir=normalize(_LightPosition-p);
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,TransformObjectToWorldNormal(v.normal),dir)));
            }
            half4 ShadowFragment() : SV_Target {return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex WardVert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            float Depth(Varyings i) : SV_Target {return i.positionCS.z;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex WardVert
            #pragma fragment WardNormal
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 WardNormal(Varyings i) : SV_Target
            {
                float3 n=normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
    }
}
