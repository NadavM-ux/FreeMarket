// The product families: laptop, phone / tablet, headphones and watch.
// Each one returns shader code with two functions: scene(p) adds the distance to every part of the product,
// material(i, q, n) says what part i is made of at point q. A product only passes its measurements (in cm) and colours.
export const v3 = c => { if (typeof c === 'string') { const n = parseInt(c.slice(1), 16); c = [n >> 16, n >> 8 & 255, n & 255].map(x => { x /= 255; return x <= .04045 ? x / 12.92 : ((x + .055) / 1.055) ** 2.4; }); } return `vec3(${c.map(x => (+x).toFixed(4)).join(',')})`; };
export const F = x => (+x).toFixed(4);
export const FAM = {};
// A smooth cable through the given points: returns the shader function `name(p)`
export const tube = (name, P, r, n = 5) => { const o = []; for (let i = 0; i < P.length - 1; i++) for (let k = 0; k < n; k++) { const t = k / n, a = P[Math.max(0, i - 1)], b = P[i], c = P[i + 1], d = P[Math.min(P.length - 1, i + 2)]; o.push(b.map((_, j) => .5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t ** 3))); } o.push(P[P.length - 1]);
  return `const vec3 ${name}P[${o.length}]=vec3[${o.length}](${o.map(x => `vec3(${x.map(F).join(',')})`).join(',')}); float ${name}(vec3 p){ vec3 bq=abs(p-vec3(${[0,1,2].map(j=>F((Math.max(...o.map(x=>x[j]))+Math.min(...o.map(x=>x[j])))/2)).join(',')}))-vec3(${[0,1,2].map(j=>F((Math.max(...o.map(x=>x[j]))-Math.min(...o.map(x=>x[j])))/2+r)).join(',')}); float bd=length(max(bq,0.)); if(bd>.5&&!exact) return bd+.1; float d=1e5; for(int i=uZero;i<${o.length - 1};i++) d=min(d,caps(p,${name}P[i],${name}P[i+1],${F(r)})); return d; }`; };
FAM.laptop = p => `
const float W=${F(p.W)},D=${F(p.D)},TB=${F(p.tb || .75)},TL=${F(p.tl || .42)},R=${F(p.R || 1.1)};
#define TH uPose.x
const vec2 KC=vec2(0,${F(p.kz ?? -3.1)}),KH=vec2(${F(p.kw)},${F(p.kd)}); const vec2 PC=vec2(${F(p.px || 0)},${F(p.pz)}),PH=vec2(${F(p.pw)},${F(p.pd)});
void scene(vec3 p){
  vec3 q=vec3(p.x,p.z,p.y-TB*.5); float b=slab(q,vec2(W,D)*.5,R,TB*.5,${F(p.f || .22)});
  float well=slab(q-vec3(KC,TB*.5),KH+.12,.35,.13,.03); b=max(b,-well); add(b,1,q);
  float kb=slab(q-vec3(KC,TB*.5),KH+.2,.3,.16,.02);
  if(kb<.4){ vec2 u=(q.xy-KC)/KH*.5+.5; vec4 k=texelFetch(uKeys,ivec2(clamp(vec2(u.x,u.y),0.,.9999)*vec2(1024,256)),0);
    vec2 c=(k.xy+k.zw)*.5,h=(k.zw-k.xy)*.5; vec2 l=q.xy-KC-c; float kd=slab(vec3(l,q.z-TB*.5+.055),h-${F(p.gap ?? .115)},.14,.055,.025);
    float edge=max(min(h.x-abs(l.x),h.y-abs(l.y)),0.)+.05; if(k.z<=k.x) kd=1e3; float dz=q.z-TB*.5; add(dz>.2?max(dz-.02,.0):min(kd,max(edge,dz)),4,vec3(q.xy-KC,k.w)); if(kd>edge&&kd>.02) { gd=min(gd,max(edge,dz)); } }
  else gd=min(gd,kb);
  vec3 v=p-vec3(0,TB+.06,-D*.5+.25); float s=sin(TH),c=cos(TH); vec3 l=vec3(v.x,dot(v.yz,vec2(s,c))-D*.5-.05,dot(v.yz,vec2(-c,s))+TL*.5-.12);
  add(slab(l,vec2(W,D)*.5,R,TL*.5,${F((p.f || .22) * .7)}),2,l);
  add(max(length(v.yz+vec2(.12,-.02))-.42,abs(v.x)-W*${F(p.hinge || .40)}),3,v);
}
Mat material(int i,vec3 q,vec3 n){
  vec3 body=${v3(p.body)},deck=${v3(p.deck || p.body)}; float rg=${F(p.rough || .38)},mt=${F(p.metal ?? 1)};
  if(i==1){ vec2 g=q.xy; if(q.z>TB*.5-.05){ float t=box2(g-PC,PH,.35); ${p.noPad ? '' : 'if(abs(t)<.018) return Mat(deck*.30,.5,mt*.5,0.,vec3(0)); if(t<0.) return Mat(deck*1.03,rg*.95,mt*.9,.06,vec3(0));'}
      ${p.sticker || ''} return Mat(deck,rg,mt,0.,vec3(0)); }
    if(q.z>-TB*.5+.03&&box2(g-KC,KH+.10,.35)<0.) return Mat(${v3(p.well || '#0b0b0c')},.6,0.,0.,${p.glow ? `${v3(p.glow)}*.55` : 'vec3(0)'}); return Mat(body,rg,mt,0.,vec3(0)); }
  if(i==2){ if(q.z>TL*.5-.05){ float t=box2(q.xy,vec2(W,D)*.5-${F(p.rim || .16)},R-.15); if(t<0.){ vec2 a=vec2(W,D)*.5-vec2(${F(p.bx || .55)},0.); float y0=-D*.5+${F(p.chin || 1.25)},y1=D*.5-${F(p.bt || .62)}; vec2 u=vec2((q.x+a.x)/(2.*a.x),(q.y-y0)/(y1-y0));
        vec3 e=vec3(0); if(box2(q.xy-vec2(0,(y0+y1)*.5),vec2(a.x,(y1-y0)*.5),${F(p.sr || .35)})<0.){ e=texture(uTexA,u).rgb; e=e*e*1.05; } return Mat(vec3(.006),.35,0.,.55,e); } }
    return Mat(body,rg,mt,0.,vec3(0)); }
  if(i==3) return Mat(vec3(.02),.5,.3,0.,vec3(0));
  vec2 u=(q.xy)/KH*.5+.5; vec4 t=texture(uTexB,vec2(u.x,1.-u.y)); vec3 kc=${v3(p.key || '#161618')}; return Mat(mix(kc,${v3(p.legend || '#d8d8da')},t.a*.9),.55,0.,.15,${p.glow ? `t.rgb*t.a*1.6` : 'vec3(0)'});
}`;
FAM.phone = p => { const n = p.lens.length; return `${p.pre || ''}
const float W=${F(p.W)},H=${F(p.H)},T=${F(p.T)},R=${F(p.R)};
const vec4 LN[${n}]=vec4[${n}](${p.lens.map(l => `vec4(${l.map(F).join(',')})`).join(',')});
void one(vec3 p){
  float b=slab(p,vec2(W,H)*.5,R,T*.5,${F(p.f || .1)}); add(b,10,p); if(b>4.) return;
  add(slab(p-vec3(${p.flip || ''}W*.5,H*.16,0),vec2(.045,${F(p.btn || .75)}),.04,.12,.02),16,p); add(slab(p-vec3(${p.same ? (p.flip || '') : '-(' + (p.flip || '')}W*.5${p.same ? '' : ')'},H*.2,0),vec2(.045,.42),.04,.12,.02),16,p); add(slab(p-vec3(${p.same ? (p.flip || '') : '-(' + (p.flip || '')}W*.5${p.same ? '' : ')'},H*.105,0),vec2(.045,.42),.04,.12,.02),16,p);
  float zb=T*.5; ${p.plate ? `{ vec3 q=p-vec3(${F(p.plate[0])},${F(p.plate[1])},zb); float d=slab(q,vec2(${F(p.plate[2])},${F(p.plate[3])}),${F(p.plate[4])},${F(p.plate[5])},${F(p.plate[6] || .06)}); gd=smin(gd,d,${F(p.blend || .001)}); if(d<=gd+.0005||(q.z>.005&&d<.02)) { gi=12; gp=q; } zb+=${F(p.plate[5])}; }` : ''}
  for(int i=uZero;i<${n};i++){ vec4 l=LN[i]; vec3 q=p-vec3(l.xy,zb); float d=length(q.xy)-l.z-.3; if(d>1.5){ gd=min(gd,d); continue; }
    float ring=cyl(q,l.z,l.w,.05); ring=max(ring,-cyl(q-vec3(0,0,l.w),l.z-${F(p.ringw || .13)},.09,.01)); add(ring,13,q); add(cyl(q-vec3(0,0,l.w-.10),l.z-${F(p.ringw || .13)},.05,.01),14,vec3(q.xy,l.z)); }
  ${(p.flash || []).map(l => `add(cyl(p-vec3(${F(l[0])},${F(l[1])},zb),${F(l[2])},.025,.01),${l[3] || 15},p-vec3(${F(l[0])},${F(l[1])},0));`).join(' ')}
}
const vec3 AT[${p.poses.length}]=vec3[${p.poses.length}](${p.poses.map(q => `vec3(${q.slice(0, 3).map(F).join(',')})`).join(',')}), TURN[${p.poses.length}]=vec3[${p.poses.length}](${p.poses.map(q => `vec3(${[q[3], q[4] || 0, q[5] || 0].map(F).join(',')})`).join(',')});
int twin=0;                   // which of the two devices is nearest
void scene(vec3 p){ for(int k=uZero;k<${p.poses.length};k++){ vec3 a=p-AT[k], t=TURN[k]; a.xz*=rot(t.x); a.yz*=rot(t.y); a.xy*=rot(t.z); float was=gd; one(a); if(gd<was) twin=k; } ${p.more || ''} }
Mat material(int i,vec3 q,vec3 n){ ${p.moreMat || ''}
  vec3 frame=${v3(p.frame)},back=${v3(p.back)};
  if(i==10){ float e=box2(q.xy,vec2(W,H)*.5,R);
    if(q.z>T*.5-.03&&e<-.05){ vec4 t=texture(uTexB,vec2(q.x/W+.5,q.y/H+.5)); back*=mix(${F(p.sh0 ?? .60)},1.14,smoothstep(-.62,.62,dot(q.xy/vec2(W,H),vec2(-.55,.85)))); return Mat(mix(back,t.rgb,t.a),${F(p.backRough ?? .32)},${F(p.backMetal ?? .0)},${F(p.backCoat ?? .5)},vec3(0)); }
    if(q.z<-T*.5+.03&&e<-.05){ vec2 u=vec2(.5-q.x/(W-2.*${F(p.bez || .28)}),q.y/(H-2.*${F(p.bezY || p.bez || .28)})+.5); ${p.upright ? 'if(twin==1) u=1.-u;' : ''} vec3 em=vec3(0); if(box2(q.xy,vec2(W,H)*.5-vec2(${F(p.bez || .28)},${F(p.bezY || p.bez || .28)}),R-.22)<0.){ em=texture(uTexA,u).rgb; em=em*em*1.02; } return Mat(vec3(.005),.3,0.,.6,em); }
    return Mat(frame,${F(p.frameRough ?? .28)},${F(p.frameMetal ?? 1)},0.,vec3(0)); }
  if(i==12) return Mat(${v3(p.plateC || p.back)},${F(p.plateRough ?? .15)},${F(p.plateMetal ?? 0)},${F(p.plateCoat ?? .8)},vec3(0));
  if(i==13) return Mat(${v3(p.ring || p.frame)},.22,1.,0.,vec3(0));
  if(i==14){ float r=length(q.xy)/q.z; vec3 c=vec3(.004); if(r<.62) c=vec3(.012,.013,.02); if(r<.44) c=vec3(.004); if(r<.30) c=mix(vec3(.012,.02,.06),vec3(.03,.012,.05),smoothstep(-.2,.2,q.x/q.z)); if(r<.13) c=vec3(.001); if(abs(r-.62)<.012||abs(r-.44)<.01) c=vec3(.05); return Mat(c,.12,0.,1.,vec3(0)); }
  if(i==15) return Mat(vec3(.93,.90,.80),.35,0.,.8,vec3(0)); if(i==17) return Mat(vec3(.004),.2,0.,1.,vec3(0));
  return Mat(frame,.28,1.,0.,vec3(0));
}`; };
FAM.over = p => `${p.pre || ''}
// over-ear headphones: cups on the x axis, band above
float oval(vec2 p,vec2 r){ float k0=length(p/r),k1=length(p/(r*r)); return k0*(k0-1.)/max(k1,1e-4); }
const vec2 CR=vec2(${F(p.cr[0])},${F(p.cr[1])}); const float BR=${F(p.br || 7.9)},BY=${F(p.by || 3.2)},SY=${F(p.sy || .80)};
void scene(vec3 p){
  float sx=sign(p.x); vec3 q=vec3(abs(p.x),p.yz);
  // cups
  vec3 c=q-vec3(${F(p.cx || 7.7)},0,0); c.xy*=rot(${F(p.tilt || -.10)}); c.xz*=rot(${F(p.toe || .06)});
  vec2 e=vec2(oval(c.zy,CR)+${F(p.fil || .9)},abs(c.x-${F(p.ct / 2)})-${F(p.ct / 2)}+${F(p.fil || .9)}); float cup=min(max(e.x,e.y),0.)+length(max(e,0.))-${F(p.fil || .9)}; add(cup*.8,20,vec3(c.zy,c.x)*vec3(sx,1,1));
  vec2 g=vec2(oval(c.zy,CR-.12)+.25,abs(c.x+.10)-.22+.05); add((min(max(g.x,g.y),0.)+length(max(g,0.))-.05)*.8,24,c);
  float o=oval(c.zy,CR-${F(p.pad || 1.15)}); vec2 w=vec2(o,(c.x+1.05)*.95); add((length(w)-${F(p.padr || .98)})*.75,21,c); add((max(oval(c.zy,CR-1.3),abs(c.x+.55)-.05))*.8,25,c);
  ${p.yoke ? `{ float yk=box2(vec2(oval(c.zy,CR)-${F(p.yoke[0])},c.x-${F(p.yoke[1])}),vec2(${F(p.yoke[2])},${F(p.yoke[3])}),${F(Math.min(p.yoke[2], p.yoke[3]) * .8)}); yk=max(yk,${F(p.yoke[4] ?? -.6)}-c.y); add(yk*.75,23,c); vec3 pv=vec3(abs(c.z)-CR.x-${F(p.yoke[0])},c.y-(${F((p.yoke[4] ?? -.6) + .1)}),c.x-${F(p.yoke[1])}); add((length(pv)-.42)*.8,23,c); }` : ''}
  // band
  vec2 b=vec2(q.x,(p.y-BY)*SY); float ang=atan(b.x,b.y),rad=length(b)-BR; float wz=mix(${F(p.bw || 1.5)},${F(p.bw2 || .75)},smoothstep(.5,1.5,ang)),th=mix(${F(p.bt || .62)},.26,smoothstep(.75,1.45,ang));
  float bd=box2(vec2(rad,p.z),vec2(th,wz),min(th,wz)*.92); bd=max(bd,(ang-${F(p.ae || 1.52)})*BR); if(b.y<0.) bd=1e3; add(max(bd,-b.y)*.75,22,vec3(ang,p.z,rad));
  ${p.arm || `vec3 a=q-vec3(BR,BY,0); float ar=caps(vec3(a.x,a.y,a.z*.62),vec3(0,.4,0),vec3(.12,-2.2,0),.24); ar=smin(ar,caps(vec3(a.x,a.y,a.z*.62),vec3(.12,-2.2,0),vec3(${F((p.cx || 7.7) + .55 - (p.br || 7.9))},${F(-(p.by || 3.2) + 1.2)},0),.26),.5); add(ar*.62,23,a);`}
  ${p.more || ''}
}
Mat material(int i,vec3 q,vec3 n){ vec3 body=${v3(p.body)}; if(i==26) return Mat(${v3(p.cableC || '#0c0c0d')},.45,0.,.2,vec3(0));
  if(i==20){ ${p.cap || ''} return Mat(body,${F(p.rough || .42)},${F(p.metal || 0)},${F(p.coat ?? .25)},vec3(0)); }
  if(i==21) return Mat(${v3(p.padC || p.body)},.62,0.,.10,vec3(0)); if(i==22) return Mat(q.z<-.05?${v3(p.padC || p.body)}:${v3(p.bandC || p.body)},.5,0.,.15,vec3(0));
  if(i==23) return Mat(${v3(p.armC || p.body)},.3,${F(p.armM ?? 0)},.3,vec3(0)); if(i==25) return Mat(vec3(.02),.9,0.,0.,vec3(0)); return Mat(body*.35,.6,0.,.1,vec3(0)); }`;

// Watches: a case (round or rounded square), a slightly domed glass, buttons and a closed strap
FAM.watch = p => { const rd = !!p.round, H2 = rd ? p.round : p.H / 2, W2 = rd ? p.round : p.W / 2; return `
float oval(vec2 p,vec2 r){ float k0=length(p/r),k1=length(p/(r*r)); return k0*(k0-1.)/max(k1,1e-4); }
const float T=${F(p.T)}; const vec2 LA=vec2(${F(p.az)},${F(p.ay)}); const float LZ=${F(p.lz)};
void scene(vec3 p){
  ${rd ? `float b=cyl(p,${F(p.round)},T*.5,${F(p.f)});` : `float b=slab(p,vec2(${F(W2)},${F(H2)}),${F(p.R)},T*.5,${F(p.f)});`} add(b,1,p);
  vec3 g=p-vec3(0,0,T*.5); ${rd ? `float gl=cyl(g,${F(p.round - (p.bezel || .2))},${F(p.gh || .10)},${F(p.gf || .06)});` : `float gl=slab(g,vec2(${F(W2 - (p.bezel || .1))},${F(H2 - (p.bezel || .1))}),${F(p.R - .1)},${F(p.gh || .10)},${F(p.gf || .08)});`} add(gl,2,p);
  ${p.parts || ''}
  vec3 c=p+vec3(0,0,LZ); float k=oval(c.zy,LA)${p.flat ? '' : ''}; float away=clamp((LA.x-c.z)/(2.*LA.x),0.,1.); float w=mix(${F(p.bw)},${F(p.bw2 || p.bw)},smoothstep(.05,.6,away));
  float s=box2(vec2(k,p.x),vec2(${F(p.bth || .13)},w),${F((p.bth || .13) * .8)}); if(c.z>0.) s=max(s,${F(H2 - .18)}-abs(p.y)); add(s*.8,3,vec3(p.x,p.y,c.z));
  ${p.lug ? `{ vec3 l=vec3(abs(p.x)-${F(p.lug[0])},abs(p.y)-${F(p.lug[1])},p.z+${F(p.lug[3] || .12)}); l.yz*=rot(${F(p.lugA || -.45)}); add(slab(l,vec2(${F(p.lugW || .24)},${F(p.lug[2])}),.12,.20,.08),1,vec3(9,9,0)); }` : ''}
  ${p.link ? `{ vec3 l=vec3(p.x,abs(p.y)-${F(p.link[0])},p.z+${F(p.link[2])}); l.yz*=rot(${F(p.link[3] || -.5)}); add(slab(l,vec2(${F(p.bw)},${F(p.link[1])}),.12,${F(p.link[4] || .16)},.06),3,vec3(p.x,9,9)); }` : ''}
}
Mat material(int i,vec3 q,vec3 n){
  if(i==1){ ${p.caseMat || ''} return Mat(${v3(p.case)},${F(p.rough ?? .22)},${F(p.metal ?? 1)},${F(p.coat ?? 0)},vec3(0)); }
  if(i==2){ vec2 u=q.xy/(2.*vec2(${F(W2)},${F(H2)}))+.5; vec3 e=vec3(0); if(n.z>.5){ e=texture(uTexA,u).rgb; e=e*e*1.15; } return Mat(vec3(.004),.25,0.,.75,e); }
  if(i==3){ ${p.bandMat || ''} return Mat(${v3(p.band)},${F(p.bandRough ?? .55)},0.,.10,vec3(0)); }
  if(i==4) return Mat(${v3(p.btn || p.case)},.2,1.,0.,vec3(0)); if(i==5) return Mat(${v3(p.accent || '#d0342c')},.4,0.,.3,vec3(0)); return Mat(vec3(.01),.4,0.,.4,vec3(0));
}`; };
