struct Strike {
    float flash, strikeX, strikeSeed, grounded;
    float strikeEnd, afterglow, strikeY, padding;
};
cbuffer Frame : register(b0) {
    float2 size; float time; float opacity;
    float gain; float layoutMode; float effectMode; float flameJump;
    float4 bands[32];
    float rainTime, rainAmount, wind, splashAmount;
    float cloudAmount, strikeCount, palette, pad1;
    Strike strikes[8];
};
float4 Vertex(uint id:SV_VertexID):SV_Position {
    return float4(id==1?3:-1,id==2?-3:1,0,1);
}

float hash1(float x) {
    x=frac(x*.1031);
    x*=x+33.33;
    return frac(x*(x+x));
}
float noise1(float x) {
    float i=floor(x), u=frac(x);
    return lerp(hash1(i),hash1(i+1),u*u*(3-2*u));
}

float band(int i) {
    float4 packedBand=bands[i/4];
    return packedBand[i%4];
}
float energyAt(float x) {
    float mirrored=abs(2*x-1);
    float f=layoutMode<.5 ? x : (layoutMode<1.5 ? mirrored : 1-mirrored);
    float index=saturate(f)*127;
    int i=min(126,(int)index);
    float amplitude=lerp(band(i),band(i+1),index-i);
    return saturate(amplitude*gain);
}

float3 curtainColor(float u,float t,float altitude) {
    float hue=.68*noise1(5.2*u+.27*t+17)+.32*noise1(13*u-.19*t);
    if(palette>.5) {
        float3 low,mid,high;
        if(palette<1.5) {
            low=float3(1,.46,.10); mid=float3(1,.12,.43); high=float3(.40,.14,1);
        } else if(palette<2.5) {
            low=float3(.01,.12,.88); mid=float3(.01,.59,1); high=float3(.14,1,.87);
        } else if(palette<3.5) {
            low=float3(.50,.32,1); mid=float3(1,.48,.76); high=float3(.82,.94,1);
        } else {
            low=float3(.95,.19,.025); mid=float3(1,.60,.055); high=float3(1,.96,.53);
        }
        float phase=.78*hue+.42*altitude;
        return lerp(lerp(low,mid,smoothstep(.17,.53,phase)),high,smoothstep(.48,.91,phase));
    }
    float3 jade=lerp(float3(.05,1,.31),float3(.27,1,.72),smoothstep(.12,.5,hue));
    float3 blue=lerp(float3(.01,.93,.98),float3(.11,.49,1),smoothstep(.58,.86,hue));
    float3 body=lerp(jade,blue,smoothstep(.41,.72,hue+.15*altitude));
    float violet=smoothstep(.43,.94,altitude)*smoothstep(.32,.77,hue);
    return lerp(body,float3(.57,.33,1),violet*.78);
}

// The curtain is a single surface z = depth(u). A slanted viewing ray
// crosses it several times where a fold turns back towards the viewer.
float sheetDepth(float u,float t,float curl) {
    float phase=21*u+.72*sin(9*u-t*.51)+t*.79;
    float sweep=53*u+1.25*sin(15*u+.86*t)-t*1.18;
    float turn=113*u+.8*sin(32*u-t*.68)+t*1.45;
    return .41*sin(phase)+(.195+.055*curl)*sin(sweep)
          +(.084+.035*curl)*sin(turn+.53*curl);
}

// Smooth the deformation across neighbouring bands, keeping each peak local.
float localEnergy(float x) {
    float dx=layoutMode<.5 ? .009 : .0045;
    return .4*energyAt(x)
         + .24*(energyAt(saturate(x-dx))+energyAt(saturate(x+dx)))
         + .06*(energyAt(saturate(x-2*dx))+energyAt(saturate(x+2*dx)));
}

// Integrate a compact quadratic density across each linear ray segment.
// Using its antiderivative keeps thin crossings visible between samples.
float segmentDensity(float a,float b) {
    float p=clamp(a,-1,1), q=clamp(b,-1,1);
    float fraction=abs(q-p)/max(abs(b-a),.00001);
    if(abs(b-a)<.00001) fraction=abs(a)<1 ? 1 : 0;
    return fraction*max(0,1-(p*p+p*q+q*q)/3);
}

// Move each sample of the folded sheet relative to the taskbar in pixels.
// The response has the same slope on both sides of the resting position.
float limitedLift(float displacement) {
    float px=displacement*size.y*.5;
    float travel=px<0 ? 10.0 : 13.0;
    float ratio=px/travel;
    return (-5.0+px*rsqrt(1+ratio*ratio))/size.y;
}

float4 aurora(float2 uv) {
    float x=uv.x, y=1-uv.y;
    float t=time*.29;
    float lean=.045*sin(9*x+.67*t)+.028*sin(18*x-.52*t);
    float u=x+y*lean+.014*y*y*sin(25*x+t);
    float e=localEnergy(lerp(x,u,.35));
    float drift=u+.011*sin(12*u-.41*t)+.006*y*sin(32*u+.71*t);
    float curl=.15+.36*y+.75*e;
    float shear=.061+.009*sin(12*u+.47*t)+.012*curl;
    float lift=.036*sin(17*drift+.73*t)+.055*e;
    float softness=clamp(.014*size.y,2.0,4.0)/size.y;
    float span=.28+.14*noise1(10*drift-.32*t)+.46*e;
    float thickness=.048+5/size.x;
    const int steps=32;
    float dz=2.0/steps;
    float previous=(-1-sheetDepth(drift-shear,t,curl))/thickness;
    float density=0, depthMoment=0, altitudeMoment=0;
    [loop] for(int i=1;i<=steps;i++) {
        float z=i*dz-1;
        float distanceToSheet=(z-sheetDepth(drift+shear*z,t,curl))/thickness;
        float mass=segmentDensity(previous,distanceToSheet);
        float depth=z-.5*dz;
        float displacement=lift+.13*depth;
        float origin=limitedLift(displacement);
        float height=y-origin;
        // Retain the former height of the upper folds as the base moves down.
        float stretch=max(0,.066+displacement-origin);
        float v=max(0,height)/(span*(1+.24*depth)+stretch);
        float coverage=smoothstep(-softness,softness,height)*exp2(-2.6*v*v-1.2*v);
        density+=mass*coverage;
        depthMoment+=depth*mass*coverage;
        altitudeMoment+=v*mass*coverage;
        previous=distanceToSheet;
    }
    float meanDepth=depthMoment/max(.0001,density);
    float altitude=altitudeMoment/max(.0001,density);
    float3 tint=curtainColor(drift+shear*meanDepth,t,altitude);
    float opticalDepth=density*dz*.75/thickness;
    float3 rgb=(1-exp(-tint*opticalDepth*(.87+.42*e)))*opacity*(1-smoothstep(.74,1,y));
    return float4(rgb,max(rgb.r,max(rgb.g,rgb.b)));
}

float fireHash(float2 cell) {
    float3 p=frac(cell.xyx*float3(.1031,.1030,.0973));
    p+=dot(p,p.yzx+33.33);
    return frac((p.x+p.y)*p.z);
}

float turbulence(float2 p) {
    float2 a=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(fireHash(a),fireHash(a+float2(1,0)),f.x),
                lerp(fireHash(a+float2(0,1)),fireHash(a+1),f.x),f.y);
}

// Rising eddies displace a continuous fuel field. Heights are normalized
// to the work strip while horizontal scales follow the pixel aspect ratio.
void fireColors(out float3 outer,out float3 inner,out float3 tip) {
    if(palette<1.5) {
        outer=float3(.05,.18,1); inner=float3(.10,.86,1); tip=float3(.55,.75,1);
    } else if(palette<2.5) {
        outer=float3(.36,.04,.95); inner=float3(.87,.38,1); tip=float3(1,.19,.62);
    } else if(palette<3.5) {
        outer=float3(.01,.60,.34); inner=float3(.50,1,.29); tip=float3(.03,.91,.96);
    } else {
        outer=float3(.99,.09,.29); inner=float3(1,.63,.34); tip=float3(1,.45,.73);
    }
}

float3 flameLight(float2 uv,float energy) {
    float y=uv.y;
    float x=uv.x*clamp(size.x/size.y,4.0,18.0);
    float t=time;
    float draft=turbulence(float2(1.9*x,2.6*y-1.25*t))-.5;
    float sway=.065*sin(4*x+1.7*t-4*y)+.32*draft;
    float2 p=float2(x+y*sway, y);
    float2 flow=p*float2(5.4,3.2)-float2(0,2.65*t);
    float curl=turbulence(flow+float2(7.4,3.2))-.5;
    flow.x+=(.48+1.55*y)*curl;
    flow.y+=.46*draft;
    float large=turbulence(flow);
    float small=turbulence(flow*2.17+float2(.3*t,-.42*t));
    float fleck=turbulence(flow*4.63+float2(5.8,-1.15*t));
    float plume=.58*large+.29*small+.13*fleck;
    float fuel=turbulence(float2(3.2*x,.93*t));
    float reach=(.38+.65*energy*flameJump)*(.74+.52*fuel);
    float heat=.69+1.17*(plume-.5)+.23*(fuel-.5)-y/reach;
    float shell=smoothstep(-.13,.12,heat);
    float core=smoothstep(.12,.74,heat);
    float3 ember=float3(1,.24,.105);
    float3 gold=lerp(float3(1,.52,.16),float3(1,.88,.46),core);
    float3 hot=lerp(ember,gold,smoothstep(.01,.4,heat));
    hot=lerp(hot,float3(1,.97,.78),smoothstep(.72,1.08,heat));
    // Follow the advected tips and edges without changing the flame shape.
    float fringe=(1-smoothstep(.04,.34,heat))*smoothstep(.22,.68,y/reach);
    float cool=fringe*smoothstep(.38,.73,.68*large+.32*small);
    float3 ice=lerp(float3(.69,.42,1),float3(.34,.78,1),
                    smoothstep(.28,.77,.64*small+.36*fuel));
    hot=lerp(hot,ice,cool);
    float glow=exp2(-5.5*y/reach)*(.45+.55*fuel);
    float3 halo=float3(.26,.105,.029);
    if(palette>.5) {
        float3 outer,inner,tip;
        fireColors(outer,inner,tip);
        hot=lerp(outer,inner,smoothstep(.01,.49,heat));
        hot=lerp(hot,lerp(inner,float3(1,1,1),.83),smoothstep(.48,1.08,heat)*(.65+.35*core));
        hot=lerp(hot,tip,cool);
        halo=.26*lerp(outer,inner,.32);
    }
    return hot*shell*(.77+.23*core)+halo*glow;
}

// Each source gets an independent clock. Keep its path inside the cell
// so a spark never jumps sideways when it crosses a pixel boundary.
float3 sparkLight(float2 uv,float energy,float seed) {
    float cells=max(1,floor(size.x/82));
    float cell=floor(uv.x*cells);
    float rate=.48+.46*hash1(cell+seed);
    float clockTime=time*rate+hash1(cell+seed+11);
    float age=frac(clockTime);
    float2 id=float2(cell+seed,floor(clockTime));
    float r=fireHash(id);
    float phase=6.283*fireHash(id+5);
    float drift=.11*sin(phase+age*5)+.055*sin(phase*3+age*9);
    float sx=.25+.50*r+drift;
    float sy=.10+(.49+.39*fireHash(id+8))*age*(1.36-.36*age);
    float2 delta=float2((frac(uv.x*cells)-sx)*size.x/cells,(uv.y-sy)*size.y);
    float radius=clamp(size.y*.003,.65,1.25)*(.85+.55*r);
    delta.y*=.55+.33*age;
    float d=dot(delta,delta)/(radius*radius);
    float glow=exp2(-1.35*d)+.16*exp2(-.13*d);
    float life=smoothstep(.01,.14,age)*(1-smoothstep(.49,1,age));
    float visible=smoothstep(.4,.62,fireHash(id+21)+.28*energy);
    float3 spark=lerp(float3(1,.85,.29),float3(1,.16,.018),age);
    if(palette>.5) {
        float3 outer,inner,tip;
        fireColors(outer,inner,tip);
        spark=lerp(lerp(inner,float3(1,1,1),.42),outer,age);
    }
    return spark*glow*life*visible;
}

float4 firePixel(float2 uv) {
    float energy=localEnergy(uv.x);
    float3 light=flameLight(uv,energy);
    light+=sparkLight(uv,energy,7.2);
    light+=sparkLight(uv,energy,38.4)*smoothstep(.23,.8,energy);
    float3 rgb=saturate(light)*opacity*(1-smoothstep(.82,1,uv.y));
    return float4(rgb,max(rgb.r,max(rgb.g,rgb.b)));
}

// Storm coordinates are measured upward from the top of the taskbar.
float cloudNoise(float2 p) {
    float value=0;
    float weight=.49;
    [unroll] for(int i=0;i<5;i++) {
        value+=weight*turbulence(p);
        p=float2(1.64*p.x-1.27*p.y,1.27*p.x+1.64*p.y)+17.4;
        weight*=.52;
    }
    return value;
}

// Keep rain and haze modulation independent of the volume integration.
float rainVariation(float2 p) {
    float speed=.014+.082*wind;
    float a=cloudNoise((p+float2(time*speed,0))*3.9+float2(0,-.086*time));
    float b=cloudNoise((p+float2(time*speed*1.62+3.4,0))*7.8+float2(.028*time,a*1.7+.11*time));
    return .64*a+.36*b;
}

// Slow humidity changes open irregular gaps across the whole depth.
float cloudCover(float2 p,float t) {
    float wet=turbulence(float2(p.x*1.07+.49*p.y,t*.33+.47*p.y+2.6));
    float gust=turbulence(float2(p.x*2.61-.76*p.y+1.9,t*-.57+p.y));
    float humidity=.65*wet+.35*gust+.32*(cloudAmount-.55);
    return smoothstep(.24,.66,humidity);
}

// Interpolate eight lattice values, four corners at a time.
float4 cloudCorners(float3 cell) {
    float3 c=cell-1024*floor(cell/1024);
    float4 h=frac((dot(c,float3(109,307,443))+float4(0,109,307,416))/1024);
    h*=h+33.33;
    return frac(h*(h+h));
}
float volumeNoise(float3 p) {
    float3 cell=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    float4 h=lerp(cloudCorners(cell),cloudCorners(cell+float3(0,0,1)),f.z);
    float2 rows=lerp(h.xz,h.yw,f.x);
    return lerp(rows.x,rows.y,f.y);
}

float cloudField(float2 uv,float energy,out float shade,out float billow,out float2 layers) {
    float2 p=float2(uv.x*min(size.x/size.y,10.5),uv.y+.036*energy);
    billow=rainVariation(p);
    layers=0;
    shade=0;
    [branch] if(uv.y<=.32 || cloudAmount<=0) return 0;
    float t=time*.21;
    p.x+=time*(.008+.078*wind);
    float wet=cloudCover(p,t);
    float fade=smoothstep(.32,.51,uv.y)*(1-smoothstep(.81,1,uv.y));
    float amount=fade*wet*cloudAmount;
    [branch] if(amount<.002) return 0;
    float center=.71+.24*(turbulence(float2(p.x*1.72,t*.48))-.5);
    float3 flow=float3(p.x*3.1,p.y*4.7,t*.69);
    float2 curl=float2(volumeNoise(flow),volumeNoise(flow.yzx+12.7))-.5;
    float2 warped=p+float2(curl.y,-curl.x)*float2(.21,.19);
    float height=(warped.y-center)/(.135+.19*wet);
    [branch] if(abs(height)>1.56) return 0;
    float detail=cloudNoise(warped*float2(17,14)+float2(.25*t,-.47*t))-.5;
    float3 origin=float3(warped*float2(3.65,4.65),t*.59);
    float transmission=1,light=0;
    // Integrate toward the back, preserving the first illuminated folds.
    [loop] for(int i=0;i<8;i++) {
        float z=(i+.5)/8;
        float depth=z-.5;
        float3 q=origin+depth*float3(.43+curl.x,.28+curl.y,1.72);
        float coarse=volumeNoise(q);
        float3 rolled=float3(q.y+q.z,q.z-q.y,1.43*q.x)*1.44;
        float middle=volumeNoise(rolled+float3(-t*.54,coarse*.85,t*.38));
        float fine=volumeNoise(q*3.85+float3(middle,-t*.79,coarse));
        float noiseValue=.56*coarse+.29*middle+.15*fine;
        float shape=.18+.24*wet-.55*height*height-.93*depth*depth;
        float mass=smoothstep(.02,.56,shape+1.36*(noiseValue-.5)+.46*detail);
        float optical=mass*amount*1.18;
        float rear=smoothstep(.38,.62,z);
        layers+=float2(rear,1-rear)*optical;
        float above=volumeNoise(q+float3(-.16,.32,-.09));
        float diffuse=saturate(.48+.25*height+1.28*(coarse-above)
                                +.47*detail+.39*(fine-.5)-.18*mass);
        float trans=exp2(-optical);
        light+=transmission*(1-trans)*diffuse;
        transmission*=trans;
    }
    shade=light/max(.0001,1-transmission);
    return 1-transmission;
}

Texture2D<float4> rainSources : register(t0);
float windSlope(int row) {
    return wind*(.49+.07*sin(.55*time)+.04*sin(.94*time))*(row==0?.91:row==1?1:1.06);
}

// Integrate the visible cloud along each slanted path just once per frame.
// X is the landing point; the extra left margin covers rain leaving the screen.
float4 RainSource(float4 pos:SV_Position):SV_Target {
    // Fourth row samples vertical cloud columns independently of wind and rain.
    if(pos.y>=3) {
        float best=0, topY=0;
        float x=pos.x/512;
        [loop] for(int j=0;j<9;j++) {
            float y=.49+.043*j;
            float shade,billow;
            float2 layers;
            float density=cloudField(float2(x,y),localEnergy(x),shade,billow,layers);
            if(density>best) { best=density; topY=y; }
        }
        return float4(best,topY,0,1);
    }
    if(cloudAmount<=0 || rainAmount<=0) return 0;
    float slope=windSlope((int)pos.y)*size.y/size.x;
    float landing=lerp(-slope,1,pos.x/512);
    float sum=0, moment=0, peak=0;
    [loop] for(int i=0;i<9;i++) {
        float y=.39+.069*i;
        float x=landing+slope*y;
        float shade,billow;
        float2 layers;
        float cover=cloudField(float2(x,y),localEnergy(saturate(x)),shade,billow,layers);
        cover*=step(0,x)*step(x,1);
        sum+=cover;
        moment+=cover*y;
        peak=max(peak,cover);
    }
    float strength=smoothstep(.025,.80,.54*peak+.46*saturate(sum/3.4));
    float energy=localEnergy(saturate(landing));
    float density=strength*saturate(rainAmount*(.89+.48*energy));
    return float4(density,moment/max(.001,sum),0,1);
}

float2 rainAt(float landing,int row) {
    float margin=windSlope(row)*size.y/size.x;
    float u=clamp((landing+margin)/(1+margin)*512-.5,0,511);
    int i=min(510,(int)u);
    return lerp(rainSources.Load(int3(i,row,0)).rg,
                rainSources.Load(int3(i+1,row,0)).rg,u-i);
}

// Shear each lane by the distance still to fall. All layers drift left.
float rainSheet(float2 px,int row,float spacing,float pitch,float speed,float seed,float scale) {
    float slope=windSlope(row);
    float lane=(px.x-slope*px.y)/spacing;
    float column=floor(lane);
    float v=(px.y+rainTime*speed*(.86+.29*hash1(column+seed)))/pitch+hash1(column+72+seed);
    float2 cell=float2(column+seed,floor(v));
    float r=fireHash(cell);
    float landing=(column+.14+.72*r)*spacing;
    float2 source=rainAt(landing*scale/size.x,row);
    float underCloud=1-smoothstep(source.y-.09,source.y+.04,px.y*scale/size.y);
    float dx=abs(frac(lane)-(.14+.72*r))*spacing;
    float f=frac(v);
    float trail=.16+.27*fireHash(cell+7);
    float lineWidth=.43+.6*fireHash(cell+17);
    float strength=smoothstep(0,.04,f)*(1-smoothstep(.04,trail,f));
    return strength*exp2(-2.4*dx*dx/(lineWidth*lineWidth))
        *smoothstep(0,.13,source.x-fireHash(cell+31))*(.4+.6*r)*underCloud;
}

// Reconstruct the same near-layer cell as rainSheet at y=0. Include
// the previous impact while its droplets are still in the air.
float impacts(float2 px,float scale) {
    float total=0;
    [branch] if(px.y>23 || splashAmount<=0 || rainAmount<=0 || cloudAmount<=0) return 0;
    [loop] for(int lane=-1;lane<=1;lane++) {
        float column=floor(px.x/11)+lane;
        float rate=813*(.86+.29*hash1(column+91))/96;
        float v=rainTime*rate+hash1(column+72+91);
        [unroll] for(int prior=0;prior<2;prior++) {
            float2 cell=float2(column+91,floor(v)-prior);
            float age=(frac(v)+prior)/rate;
            float r=fireHash(cell);
            float landing=(column+.14+.72*r)*11;
            float density=rainAt(landing*scale/size.x,2).x;
            float weight=smoothstep(0,.13,density-fireHash(cell+31))*smoothstep(.28,.86,r);
            float2 d=px-float2(landing,0);
            float water=exp2(-.28*d.x*d.x-.65*d.y*d.y-60*age);
            [unroll] for(int j=0;j<3;j++) {
                float seed=fireHash(cell+float2(j*13,23));
                float life=age/(.09+.103*seed);
                float peak=(3+14*seed*seed)*(.35+.8*splashAmount);
                float dx=(j==0?-1:1)*(2+7*fireHash(cell+39+j))*life;
                float2 offset=d-float2(dx,4*peak*life*(1-life));
                offset.y*=.77;
                water+=exp2(-1.65*dot(offset,offset))*(1-smoothstep(.64,1,life));
            }
            total+=water*weight;
        }
    }
    return total*splashAmount;
}

// Piecewise linear displacement keeps a discharge fixed throughout its fade.
float fracture(float u,float seed) {
    float i=floor(u);
    return lerp(hash1(i+seed),hash1(i+1+seed),frac(u))-.5;
}
float channelX(Strike bolt,float h,float widthRatio) {
    float zig=.16*fracture(h*6,bolt.strikeSeed)+.06*fracture(h*18,bolt.strikeSeed+11)
             +.025*fracture(h*53,bolt.strikeSeed+51)+.011*fracture(h*135,bolt.strikeSeed+86);
    return lerp(bolt.strikeEnd,bolt.strikeX,h)+zig*widthRatio*4*h*(1-h);
}
// Optical depths behind and in front of a discharge inside the volume.
float cloudFlash(Strike bolt,float2 uv,float2 layers) {
    float2 d=(uv-float2(bolt.strikeX,bolt.strikeY))*float2(min(size.x/size.y,9),1);
    float spread=.065*fracture(5*d.x,bolt.strikeSeed);
    float source=exp2(-2.75*d.x*d.x-27*(d.y-spread)*(d.y-spread));
    float through=exp2(-1.75*layers.y);
    float litBack=1-exp2(-2.1*layers.x);
    float scatter=layers.y*exp2(-2.8*layers.y);
    return saturate(bolt.flash*source*(1.87*litBack*through+2.68*scatter));
}

float discharge(Strike bolt,float2 uv,float rain,float spray) {
    float aspect=size.x/size.y;
    float2 d=(uv-float2(bolt.strikeX,bolt.strikeY))*float2(aspect,1);
    float scattered=exp2(-4*d.x*d.x-4*d.y*d.y);
    float light=scattered*(.06*(1-smoothstep(.4,.64,uv.y))+.51*rain);
    [branch] if(bolt.grounded>.5 && uv.y<bolt.strikeY) {
        float h=saturate(uv.y/bolt.strikeY);
        float dx=abs(uv.x-channelX(bolt,h,1/aspect))*size.x;
        float unit=clamp(size.y/310,.85,1.9);
        float radius=dx/unit;
        float core=exp2(-.87*radius*radius)+.55*exp2(-.23*radius);
        float halo=exp2(-4.2*dx/max(180.0,size.y));
        float forks=0;
        [unroll] for(int j=0;j<4;j++) {
            float s=bolt.strikeSeed+23*j;
            float forkAt=.28+.16*j+.12*hash1(s);
            float k=(forkAt-h)/(.12+.37*hash1(s+21));
            float offset=(j%2==0?1:-1)*k*(.10+.21*hash1(s+12));
            offset+=saturate(k*8)*(.07*fracture(k*7,s)+.023*fracture(k*32,s+39));
            float dist=abs((uv.x-channelX(bolt,forkAt,1/aspect))*aspect-offset)*size.y/unit;
            forks+=step(0,k)*(1-smoothstep(.07,1,k))*exp2(-1.6*dist);
        }
        light+=(1-smoothstep(bolt.strikeY-.055,bolt.strikeY,uv.y))*
            (core*1.9+.84*forks+halo*(.21+3.2*rain+2.3*spray));
    }
    return saturate(light*bolt.flash)*(1-smoothstep(.83,.98,uv.y));
}

// Spread reflected light along the boundary, above the taskbar only.
float strikeReflection(Strike bolt,float2 uv,float rain,float spray) {
    float2 hit=float2(uv.x-bolt.strikeEnd,uv.y)*size;
    float unit=clamp(size.y/165,.9,1.75);
    float2 d=hit/unit;
    float core=exp2(-.019*d.x*d.x-.047*d.y*d.y);
    float glint=exp2(-abs(d.x)/36-d.y/3.3);
    float pool=exp2(-.00024*d.x*d.x-.0021*d.y*d.y);
    float scattered=pool*(.23+2.6*rain+3.5*spray);
    return saturate(bolt.flash*1.5*core+bolt.afterglow*(.87*glint+scattered))
        *(1-smoothstep(.29,.6,uv.y));
}

float4 stormPixel(float2 uv) {
    float2 px=uv*size;
    float energy=localEnergy(uv.x);
    float shade,billow;
    float2 layers;
    float cloud=cloudField(uv,energy,shade,billow,layers);
    float scale=clamp(size.y/350,.72,1.7);
    float2 rainPx=px/scale;
    float rain=.31*rainSheet(rainPx,0,4.6,39,335,12,scale)
              +.55*rainSheet(rainPx,1,7.2,66,565,58,scale)
              +.68*rainSheet(rainPx,2,11,96,813,91,scale);
    float rainMask=1-smoothstep(.47+.15*billow,.74+.11*billow,uv.y);
    rain*=rainMask*(.78+.35*energy);
    float spray=impacts(rainPx,scale);
    float2 mist=rainAt((px.x-windSlope(1)*px.y)/size.x,1);
    float haze=mist.x*rainMask*(.15+.22*billow)*(1-smoothstep(mist.y-.1,mist.y+.04,uv.y));
    float3 tint=lerp(float3(.034,.046,.066),float3(.54,.59,.65),shade*shade);
    float3 rgb=lerp(float3(.087,.117,.15)*haze,tint,cloud);
    float alpha=cloud+haze*(1-cloud);
    float transmitted=0, illumination=0;
    [loop] for(int n=0;n<(int)strikeCount;n++) {
        Strike bolt=strikes[n];
        float distanceX=min(abs(uv.x-bolt.strikeX),abs(uv.x-bolt.strikeEnd));
        if(distanceX>1.8*size.y/size.x+.06) continue;
        transmitted=max(transmitted,cloudFlash(bolt,uv,layers));
        float glow=discharge(bolt,uv,rain,spray);
        if(bolt.grounded>.5) glow+=(1-glow)*strikeReflection(bolt,uv,rain,spray);
        illumination=max(illumination,glow);
    }
    rgb=lerp(rgb,float3(.79,.89,1),transmitted);
    alpha+=transmitted*(1-alpha);
    float drops=saturate(rain+spray);
    rgb=lerp(rgb,float3(.68,.77,.86),drops);
    alpha+=drops*(1-alpha);
    rgb=lerp(rgb,float3(.86,.93,1),illumination);
    alpha+=illumination*(1-alpha);
    return float4(rgb,alpha)*opacity;
}

float4 Pixel(float4 pos:SV_Position):SV_Target {
    float2 uv=pos.xy/size;
    [branch] if(effectMode>1.5) return stormPixel(float2(uv.x,1-uv.y));
    [branch] if(effectMode>.5) return firePixel(float2(uv.x,1-uv.y));
    return aurora(uv);
}
