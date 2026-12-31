// The graphics-card programs of the 3D product view (GLSL, WebGL 2).
//
// There are no 3D files. A product is a function map(p): "how far is point p from the product?".
// To draw a pixel we walk along a ray in steps of exactly that distance until it is 0 (ray marching).
//   LIVE  - finds the point a pixel looks at and works out its light: the lamps, their mirror image, the shade.
//   SHOW  - sets the exposure and writes the final colour (and mixes in the smooth picture once the product stands still).
// The product itself (scene + material) is added at the end of COMMON by shapes.js / models.js.

export const COMMON = `#version 300 es
precision highp float; precision highp int; precision highp sampler2D;
uniform sampler2D uPrev, uTexA, uTexB, uTexC, uKeys;   // the frames before, the screen, the letters, key colours, key positions
uniform vec4 uView;            // pixel -> direction: xy scale, zw offset
uniform vec4 uBound;           // a ball around the product: centre and radius
uniform vec3 uCam, uTgt;
uniform float uSpin, uGround, uShadow;
uniform vec2 uPose;            // x: angle of a laptop lid, y: brightness of the screen
uniform int uZero;             // always 0. It keeps the loops below as loops, so the program is ready several times faster
uniform vec3 uKeep;           // xy: a tiny shift of the ray, z: 1 = add to the frames before (smooth edges when it stands still)
out vec4 outc;
#define PI 3.14159265

struct Mat { vec3 a; float r; float m; float c; vec3 e; };   // colour, roughness, metal, clear coat, own light
mat2 rot(float a){ float c=cos(a), s=sin(a); return mat2(c,-s,s,c); }

// ---------- distances to simple shapes ----------
float box2(vec2 p,vec2 b,float r){ vec2 q=abs(p)-b+r; return min(max(q.x,q.y),0.)+length(max(q,0.))-r; }
float slab(vec3 p,vec2 b,float R,float h,float f){ vec2 w=vec2(box2(p.xy,b,R)+f,abs(p.z)-h+f); return min(max(w.x,w.y),0.)+length(max(w,0.))-f; }
float cyl(vec3 p,float r,float h,float f){ vec2 w=vec2(length(p.xy)-r+f,abs(p.z)-h+f); return min(max(w.x,w.y),0.)+length(max(w,0.))-f; }
float ell(vec3 p,vec3 r){ float k0=length(p/r), k1=length(p/(r*r)); return k0*(k0-1.)/max(k1,1e-4); }
float caps(vec3 p,vec3 a,vec3 b,float r){ vec3 pa=p-a, ba=b-a; float h=clamp(dot(pa,ba)/dot(ba,ba),0.,1.); return length(pa-ba*h)-r; }
float torus(vec3 p,float R,float r){ return length(vec2(length(p.xy)-R,p.z))-r; }
float smin(float a,float b,float k){ float h=max(k-abs(a-b),0.)/k; return min(a,b)-h*h*k*.25; }
float smax(float a,float b,float k){ return -smin(-a,-b,k); }

// ---------- the product: nearest part, its distance and the point in the part's own coordinates ----------
float gd; int gi; vec3 gp;
bool exact=false;               // walking may use a quick "at least this far"; shade needs the real distance
void add(float d,int i,vec3 q){ if(d<gd){ gd=d; gi=i; gp=q; } }
void scene(vec3 p); Mat material(int i,vec3 q,vec3 n);
float map(vec3 p){ gd=1e5; scene(p); return gd; }
vec3 normal(vec3 p,float e){                          // the way the surface looks: the distance grows fastest straight away from it
  vec3 n=vec3(0);
  for(int i=uZero;i<4;i++){ vec3 k=i==0?vec3(1,-1,-1):i==1?vec3(-1,-1,1):i==2?vec3(-1,1,-1):vec3(1); n+=k*map(p+k*e); }
  return normalize(n);
}

// ---------- the photo studio: soft light above, a tall strip on each side, dark cards that draw the edges ----------
// s = how blurred the lights look (a rough surface mirrors them softly)
float lamp(vec2 p,vec2 b,float s){ return smoothstep(s,-s,box2(p,b,.08))*(b.x/(b.x+s*.55))*(b.y/(b.y+s*.55)); }
float sbox(vec2 p,vec2 b,float s){ return smoothstep(s,-s,box2(p,b,.08)); }
vec3 studio(vec3 d,float s){
  d.xz*=rot(uSpin);                                   // the lights stay with the camera: the product turns, not the room
  float up=d.y; vec3 c=mix(vec3(.62),vec3(.98),smoothstep(-.3,.9,up));
  if(up<0.) c=mix(vec3(.80),vec3(.55),smoothstep(0.,-.5,up));
  float az=atan(d.x,d.z), k=1./(1.+s*2.);
  c*=1.-.72*k*smoothstep(.34+s*.5,.12,abs(up-.16))*smoothstep(.5,.9,abs(az))*smoothstep(2.6,2.1,abs(az));
  if(s<.01){
    if(up>.05){ vec2 q=d.xz/max(up,.05); c+=3.4*sbox(q-vec2(-.15,-.1),vec2(1.0,.62),.10); }
    c+=5.0*sbox(vec2(az+1.18,up-.42),vec2(.17,.40),.05)+2.6*sbox(vec2(az-1.32,up-.40),vec2(.13,.36),.05);
    c+=1.6*sbox(vec2(abs(az)-2.75,up-.55),vec2(.28,.18),.10);
  } else {
    if(up>.05){ vec2 q=d.xz/max(up,.05); c+=3.4*lamp(q-vec2(-.15,-.1),vec2(1.0,.62),.10+s*1.4)*smoothstep(.05,.05+s*.5,up); }
    c+=5.0*lamp(vec2(az+1.18,up-.42),vec2(.17,.40),.05+s)+2.6*lamp(vec2(az-1.32,up-.40),vec2(.13,.36),.05+s);
    c+=1.6*lamp(vec2(abs(az)-2.75,up-.55),vec2(.28,.18),.10+s);
  }
  return c;
}

// ---------- the ray of a pixel, and where it enters and leaves the ball around the product ----------
vec3 ray(vec2 px){
  vec2 q=px*uView.xy+uView.zw; vec3 f=normalize(uTgt-uCam), r=normalize(cross(f,vec3(0,1,0)));
  return normalize(f+q.x*r+q.y*cross(r,f));
}
vec2 ball(vec3 o,vec3 d){
  vec3 k=o-uBound.xyz; float b=dot(k,d), h=b*b-dot(k,k)+uBound.w*uBound.w;
  return h<0.?vec2(-1.):vec2(max(-b-sqrt(h),.004),-b+sqrt(h));
}
`;

export const LIVE = `
float march(vec3 o,vec3 d,float t,float end){
  for(int i=uZero;i<110;i++){ float h=map(o+d*t); if(h<.0011*(1.+t*.012)) return t; t+=h*.95; if(t>end) break; }
  return -1.;
}
// soft light from every side for a surface that looks towards n (the studio, summed up in nine numbers)
float soft(vec3 n){
  n.xz*=rot(uSpin);
  return max(.2,(4.5206*.282095+.488603*(2.1191*n.y-.0898*n.z-.3072*n.x)+1.092548*(-.1246*n.x*n.y-.0808*n.y*n.z-.0689*n.x*n.z)
    -.3446*.315392*(3.*n.z*n.z-1.)-.4144*.546274*(n.x*n.x-n.y*n.y)));
}
// how much of that light is blocked by the product itself
float corner(vec3 p,vec3 n){
  float o=0.; exact=true;
  for(int i=uZero;i<4;i++){ float h=i==0?.18:i==1?.7:i==2?1.9:4.5; o+=(.34-.06*float(i))*clamp(1.-map(p+n*h)/h,0.,1.); }
  return 1.-o;
}
void main(){
  vec4 before=uKeep.z>0.?texelFetch(uPrev,ivec2(gl_FragCoord.xy),0):vec4(0);
  vec3 o=uCam, d=ray(gl_FragCoord.xy+uKeep.xy); vec2 b=ball(o,d); float t=b.y>0.?march(o,d,b.x,b.y):-1.;
  if(t<0.){                                           // no product here: only its shadow on the table
    float al=0., tg=d.y<0.?(uGround-o.y)/d.y:-1.; vec3 g=o+d*tg;
    if(uShadow>0.&&tg>0.&&length(g-uBound.xyz)<uBound.w*1.7){
      exact=true; float k=0., far=length(g.xz-uBound.xz)/uBound.w;
      for(int i=uZero;i<4;i++){ float h=uBound.w*(i==0?.03:i==1?.12:i==2?.32:.7); k+=(.40-.10*float(i))*clamp(1.-map(g+vec3(0,h,0))/h,0.,1.); }
      al=min(k*uShadow*1.15,1.)*smoothstep(1.7,.6,far);
    }
    outc=before+vec4(0,0,0,al); return;
  }
  vec3 p=o+d*t; map(p); int id=gi; vec3 q=gp, n=normal(p,.0012*(1.+t*.01)); if(dot(n,d)>0.) n=-n;
  Mat m=material(id,q,n); vec3 r=reflect(d,n), s=p+n*.02;
  float shade=corner(s,n), nv=pow(1.-max(dot(-d,n),0.),5.), F=.04+.96*nv;
  float clear=1.;                                     // is something in the way of the mirror image?
  for(int i=uZero;i<2;i++) clear*=i==0?clamp(map(s+r*.9)/.5,0.,1.):clamp(map(s+r*3.2)/1.4,.25,1.);
  vec3 rough=studio(r,m.r*m.r*1.5+.012), gloss=studio(r,.012);
  vec3 L=m.e*uPose.y;
  L+=m.a*(1.-m.m)*(1.-m.c*F)*soft(n)*shade;
  L+=(1.-m.m)*(1.-m.c)*F*(1.-m.r*.6)*rough*clear;
  L+=m.m*mix(m.a,vec3(1),.6*nv)*rough*mix(shade,clear,.55);
  L+=m.c*F*gloss*clear;
  outc=before+vec4(min(L,vec3(7)),1.);
}`;

export const SHOW = `#version 300 es
precision highp float; precision highp sampler2D;
uniform sampler2D uLive, uSmooth; uniform float uCount, uMix, uExp;
uniform vec2 uPart;            // the part of the quick picture that is in use (it is drawn smaller on slow graphics cards)
in vec2 v; out vec4 o;
vec3 tone(vec3 x){ x*=uExp; vec3 a=x*(2.2*x+.06)/(x*(2.1*x+.62)+.16); return pow(clamp(a,0.,1.),vec3(1./2.2)); }
vec4 look(vec4 c){ float a=clamp(c.a,0.,1.); return vec4(a>.001?tone(c.rgb/a)*a:vec3(0),a); }
void main(){
  vec4 a=look(texture(uLive,min(v*uPart,uPart-.5/vec2(textureSize(uLive,0)))));
  o=uMix>0.?mix(a,look(texture(uSmooth,v)/max(uCount,1.)),uMix):a;
  vec2 e=smoothstep(vec2(0),vec2(.09),min(v,1.-v));                     // a soft shadow must not end in a straight line at the edge
  o*=mix(e.x*e.y,1.,smoothstep(.6,.98,o.a));
}`;

export const VERTEX = `#version 300 es
in vec2 a; out vec2 v; void main(){ v=a*.5+.5; gl_Position=vec4(a,0,1); }`;
