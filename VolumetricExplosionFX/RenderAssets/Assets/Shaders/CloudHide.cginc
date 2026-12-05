#ifndef VEFX_CLOUD_HIDE
#define VEFX_CLOUD_HIDE
// VFX Reconfigured 0.11.2: how much of an effect shows through EVE's raymarched clouds in front of it (Composite,
// NukeGlare, ExoticGlow, HeroFlare). Declare _CameraDepthTexture before including this file.
//
// EVE publishes, for the camera being drawn:
//  - scattererReconstructedCloud: the cloud image; alpha is the light that gets through the clouds on the pixel (white
//    where there are none).
//  - historyDistance (RHalf): the clouds' distance along the pixel's ray, weighted by what they hide, in units of 100 m
//    (EVE's reconstruct shader writes distance * 0.01 and reads it back * 100; -1: none). Last frame's, which is close
//    enough for a cloud.
// An effect nearer than that distance is in front of the clouds and shows fully; one beyond it is dimmed by all of their
// light (a soft step across 40% of the distance). The layers' altitudes are only a fallback without historyDistance: they
// spread the cloud evenly through the whole height of the layers, and a thin haze band the eye stands in dimmed an
// explosion in front of a dense deck as if the deck were before it.
sampler2D scattererReconstructedCloud, historyDistance;
float _VefxCloudOcc, _VefxCloudDist;
float4 _VefxCloudLo, _VefxCloudHi, _VefxEyeUp, _VefxPlanetRadius;
float4 _VefxDeckLo, _VefxDeckHi;   // 0.11.4: the layers without ground-level fog and rain (CloudLayers.DeckLo/DeckHi)

// Length of the ray [0, len] inside the sphere of altitude h (radius R + h); the eye at altitude alt, b = the eye's
// distance from the centre times the cosine of the ray to the zenith. (The altitude difference is exact: the sphere's
// equation written from it keeps float precision at a planet's radius.)
float VefxInSphere(float b,float alt,float h,float R,float len)
{
    float q=(alt-h)*(2*R+alt+h);
    float disc=b*b-q;
    if(disc<=0) return 0;
    float s=sqrt(disc);
    return max(min(-b+s,len)-max(-b-s,0),0);
}
float VefxInLayers(float b,float alt,float R,float len)
{
    float sum=0;
    [unroll] for(int k=0;k<4;k++)
        if(_VefxCloudHi[k]>_VefxCloudLo[k]) sum+=max(VefxInSphere(b,alt,_VefxCloudHi[k],R,len)-VefxInSphere(b,alt,_VefxCloudLo[k],R,len),0);
    return sum;
}
// VFX Reconfigured 0.11.4: the distance along the ray where it first enters a cloud deck (0 with the eye inside one; 1e9
// if it never does; -1 without decks). A deck is the shell between the spheres of its bottom and top: along the ray, the
// stretch inside the top's sphere less the one inside the bottom's.
float VefxDeckEntry(float b,float alt,float R)
{
    float entry=1e9; bool found=false;
    [unroll] for(int k=0;k<4;k++)
    {
        if(_VefxDeckHi[k]<=_VefxDeckLo[k]) continue;
        found=true;
        float hq=(alt-_VefxDeckHi[k])*(2*R+alt+_VefxDeckHi[k]), hd=b*b-hq;
        if(hd<=0) continue;
        float hs=sqrt(hd), h0=-b-hs, h1=-b+hs;
        if(h1<=0) continue;
        float lq=(alt-_VefxDeckLo[k])*(2*R+alt+_VefxDeckLo[k]), ld=b*b-lq;
        float e=max(h0,0);
        if(ld>0)
        {
            float ls=sqrt(ld), l0=-b-ls, l1=-b+ls;
            if(l1>0&&l0<=e) e=l1;   // (starting inside the bottom's sphere, below the deck: it begins where the ray leaves it)
        }
        if(e<h1) entry=min(entry,e);
    }
    return found?entry:-1;
}
// uv: the pixel on the screen; dir: its world ray (unit); k: the ray's length per metre of eye depth; front: the effect's
// distance along the ray (m). 1: nothing in front.
float VefxCloudSeen(float2 uv,float3 dir,float k,float front)
{
    if(_VefxCloudOcc<0.5) return 1;
    float through=saturate(tex2Dlod(scattererReconstructedCloud,float4(uv,0,0)).a);
    if(through>0.995) return 1;
    float share;
    float D=_VefxCloudDist>0.5?tex2Dlod(historyDistance,float4(uv,0,0)).r*100:-1;
    if(D>0)
    {
        // 0.11.4: with the eye inside a cloud deck the cloud is taken as spread evenly from the eye out to as far again
        // past EVE's weighted distance: the explosion halfway out is half hidden (the soft step round the distance alone
        // showed the part of an explosion inside the layer as if in clear air, the cloud being, on the whole, beyond it).
        // 0.11.5: only then. Looking into a deck from outside, the spread began where the ray enters the deck's altitudes,
        // and a mushroom cap in clear air at those heights, with scattered clouds far behind it, was taken as half inside
        // cloud: its opacity was cut and the clouds behind it showed through. There the cloud is where EVE says (the soft
        // step round its distance), as without decks or with the cloud nearer than any deck (fog).
        float R=_VefxPlanetRadius.x, alt=_VefxEyeUp.w;
        float entry=VefxDeckEntry((R+alt)*dot(_VefxEyeUp.xyz,dir),alt,R);
        if(entry==0) share=saturate(front/max(2*D,50));
        else share=saturate((front-0.8*D)/(0.4*D+1));
    }
    else
    {
        // (the sky's depth is the far plane: kept finite)
        float scene=max(min(LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(uv,0,0))),2e6)*k,front);
        float R=_VefxPlanetRadius.x, alt=_VefxEyeUp.w;
        float b=(R+alt)*dot(_VefxEyeUp.xyz,dir);
        float total=VefxInLayers(b,alt,R,scene);
        if(total<1) return 1;
        share=saturate(VefxInLayers(b,alt,R,front)/total);
    }
    return exp2(share*log2(max(through,1e-3)));
}
// VFX Reconfigured 0.11.3: the dimming is done in the light the clouds are blended in. EVE (Scatterer's version of its
// composite) takes the background out of Scatterer's tonemapping (TONEMAPPING_MODE, a global Scatterer sets), multiplies it
// by the light through the clouds, adds the clouds and tonemaps again. Multiplied on the screen's tonemapped colour
// instead, a fireball behind a thin cloud letting a tenth of the light through went nearly black; in the light it stays a
// glow through the cloud. The curves are the shapes Scatterer's settings name (written out here, not copied): 2, a
// filmic curve, ((1.71x+0.15)x+0.004)/((1.71x+1.5)x+0.06)-1/15 scaled to white 1.3148; 1, an exponential 1-exp(-x);
// 0, none.
int TONEMAPPING_MODE;
float3 VefxToneOut(float3 x)
{
    if(TONEMAPPING_MODE==2) return (((1.71*x+0.15)*x+0.004)/((1.71*x+1.5)*x+0.06)-1.0/15)*1.31483781;
    if(TONEMAPPING_MODE==1) return 1-exp(-x);
    return x;
}
float3 VefxToneIn(float3 y)
{
    if(TONEMAPPING_MODE==2)
    {
        // (the curve's quadratic solved for x, written to stay exact where its leading term vanishes)
        float3 s=min(max(y,0)/1.31483781,0.92)+1.0/15;   // (the curve never reaches 14/15: kept below; a core brighter than white stays brighter)
        float3 a=1.71*(s-1), b=1.5*s-0.15, c=0.06*s-0.004;
        return max(2*c/max(sqrt(max(b*b-4*a*c,0))-b,1e-6),0);
    }
    if(TONEMAPPING_MODE==1) return -log(1-clamp(y,0,0.995));
    return y;
}
// A colour drawn on the screen (tonemapped) with the share v of its light left after the clouds in front of it.
float3 VefxCloudDim(float3 c,float v)
{
    if(v>=0.999) return c;
    if(TONEMAPPING_MODE!=1&&TONEMAPPING_MODE!=2) return c*v;
    return max(VefxToneOut(VefxToneIn(c)*v),0);
}
// The same for a glare or glow anchored in the world: viewPos, the pixel's point on its camera-facing quad (view space);
// front, the distance from the eye to what gives the light (m).
float VefxCloudSeenAt(float2 uv,float3 viewPos,float front)
{
    float d=max(length(viewPos),1e-3);
    float3 dir=mul((float3x3)UNITY_MATRIX_I_V,viewPos/d);
    return VefxCloudSeen(uv,dir,d/max(-viewPos.z,1e-3),front);
}
#endif
