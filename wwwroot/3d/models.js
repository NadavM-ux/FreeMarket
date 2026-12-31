// The 34 products: measurements, colours, camera and wallpaper. The key is the picture's file name.
// cam: [turn, height angle, distance]   tgt: the point the camera looks at   ground: height of the table
import { FAM, F, v3, tube } from './shapes.js';
import { C, UI, round, L, LAPKEYS, WIDEKEYS, turn, keys, dunes, petals, clouds, phoneScreen, tabletScreen, faceApple, faceGalaxy, faceGarmin, faceFitbit } from './screens.js';

// Where the shop's picture of the product sits in the camera's view: left, bottom, right, top (1 = half the view's height).
// The live view starts exactly on top of the picture.
export const FRAMES={"acer-swift-go-14":[-1.13,-0.9517,1.1233,0.865],
 "airpods-pro-2":[-1.11,-0.6217,1.2133,0.4183],
 "anker-737-powerbank":[-0.7383,-0.9667,0.74,0.905],
 "apple-magsafe-charger":[-1.145,-0.65,1.2367,0.4383],
 "apple-watch-series-10":[-0.7533,-0.665,0.705,0.61],
 "asus-vivobook-15":[-1.1417,-0.905,1.1467,0.8683],
 "bose-qc-ultra":[-0.8217,-0.7533,0.8433,0.71],
 "dell-xps-14":[-1.145,-0.9567,1.14,0.8583],
 "fitbit-charge-6":[-0.7433,-0.655,0.625,0.5983],
 "galaxy-a55":[-1.1433,-1.03,1.045,0.885],
 "galaxy-buds3-pro":[-1.0467,-0.635,1.21,0.4433],
 "galaxy-s24-ultra":[-1.1583,-1.0467,1.06,0.895],
 "galaxy-tab-s9-fe":[-0.9567,-0.7067,0.9333,0.5583],
 "galaxy-watch7":[-0.7533,-0.6917,0.7717,0.6417],
 "garmin-forerunner-265":[-0.775,-0.7167,0.8017,0.6633],
 "hp-pavilion-15":[-1.145,-0.9083,1.1517,0.8767],
 "ipad-10th-gen":[-1.06,-0.91,0.8617,0.7783],
 "ipad-air-11-m2":[-1.0533,-0.905,0.855,0.775],
 "iphone-15":[-1.0483,-0.94,0.95,0.8083],
 "iphone-16-pro":[-1.0633,-0.955,0.965,0.82],
 "jbl-tune-770nc":[-0.8017,-0.6883,0.8283,0.6683],
 "keychron-k2":[-1.2183,-0.6517,1.2067,0.4633],
 "lenovo-ideapad-slim-5":[-1.13,-0.9533,1.1233,0.8833],
 "lenovo-tab-p12":[-0.9683,-0.7117,0.9333,0.565],
 "logitech-mx-master-3s":[-0.8717,-0.6317,0.825,0.53],
 "macbook-air-13-m3":[-1.0917,-0.9367,1.095,0.84],
 "oneplus-12r":[-1.1583,-1.045,1.06,0.8967],
 "pixel-9":[-1.085,-0.975,0.9867,0.8383],
 "razer-blade-14":[-1.15,-0.97,1.135,0.9283],
 "samsung-t7-ssd-1tb":[-1.0733,-0.92,0.98,0.4733],
 "sennheiser-hd-560s":[-1.115,-0.8633,0.85,0.7217],
 "sony-wh-1000xm5":[-0.84,-0.7517,0.875,0.7033],
 "surface-laptop-go-3":[-1.1,-0.9567,1.0867,0.8783],
 "xiaomi-14t":[-1.1383,-1.025,1.04,0.8817]};
// The space the product needs when it turns: x and z of the axis, the radius around it, the lowest and the highest point.
export const SPACE={"macbook-air-13-m3":[0,-3.5,20.63,0.02,21.23],
 "dell-xps-14":[0,-3.25,21.18,0.02,21.73],
 "lenovo-ideapad-slim-5":[0,-3.38,21.08,0.02,22.23],
 "acer-swift-go-14":[0,-3.38,21.08,0.02,21.73],
 "asus-vivobook-15":[0,-3.5,23.35,0.02,23.23],
 "hp-pavilion-15":[0,-3.63,23.43,0.02,23.48],
 "razer-blade-14":[0,-3.5,21.5,0.02,22.98],
 "surface-laptop-go-3":[0,-3.13,19.29,0.02,20.73],
 "iphone-16-pro":[0.38,-0.25,7.42,0.02,14.97],
 "iphone-15":[0.38,-0.13,7.48,0.02,14.72],
 "galaxy-s24-ultra":[0.5,-0.25,8.09,0.02,16.23],
 "galaxy-a55":[0.38,-0.25,7.98,0.02,16.23],
 "pixel-9":[0.38,-0.25,7.42,0.02,15.47],
 "xiaomi-14t":[0.38,-0.25,7.76,0.02,16.23],
 "oneplus-12r":[0.5,-0.25,7.76,0.02,16.48],
 "ipad-air-11-m2":[-1.38,-1,13.63,0.02,24.73],
 "ipad-10th-gen":[-1.5,-1,13.75,0.02,24.98],
 "galaxy-tab-s9-fe":[-1.25,0.63,16.03,0.02,17.23],
 "lenovo-tab-p12":[-1.38,0.75,18.24,0.02,19.73],
 "sony-wh-1000xm5":[0,-0.13,11.08,-4.72,11.47],
 "bose-qc-ultra":[0,-0.13,10.66,-4.97,11.47],
 "jbl-tune-770nc":[0,-0.13,10.5,-3.98,10.97],
 "sennheiser-hd-560s":[-1.38,1,12.46,-5.22,11.72],
 "apple-watch-series-10":[-0.13,-2.38,3.57,-3.23,3.23],
 "galaxy-watch7":[0,-2.5,3.74,-3.23,3.23],
 "garmin-forerunner-265":[0,-2.5,3.88,-3.48,3.48],
 "fitbit-charge-6":[0,-2.13,2.99,-2.73,2.73],
 "airpods-pro-2":[0.75,0.38,6.95,0.02,4.72],
 "galaxy-buds3-pro":[0.88,0.38,6.9,-0.23,4.72],
 "logitech-mx-master-3s":[0.38,0,7.02,0.02,4.97],
 "keychron-k2":[0,0,16.88,-0.23,3.73],
 "anker-737-powerbank":[-0.13,0.13,3.65,0.02,15.72],
 "samsung-t7-ssd-1tb":[-0.5,0.75,9.02,0.02,0.97],
 "apple-magsafe-charger":[1.38,0.13,8.97,0.02,0.72]};

export const SCENES={};
// ---------- laptops: same camera, own proportions, colour, keyboard and wallpaper ----------
const LCAM={fam:'laptop',cam:[.40,.30,112],tgt:[.4,8.6,-1.2],fov:20};
const lap=(id,p,wall,rows=LAPKEYS,over={})=>SCENES[id]={...LCAM,...over,p:{rough:.42,...p},tex:async()=>({a:wall(),...keys(p.kw,p.kd,rows,{color:p.legend||'#c9ccd2',rgb:p.rgb})})};
const notch=w=>{const g=w.getContext('2d');g.fillStyle='#000';round(g,735,-20,130,48,10);g.fill();return w};
lap('macbook-air-13-m3',{W:30.4,D:21.5,tb:.72,R:1.25,body:'#2e3642',deck:'#2c343f',kw:13.6,kd:5.0,kz:-3.6,pw:6.6,pd:4.0,pz:6.1,key:'#0d0e10',well:'#11151b',sr:.55,chin:.95,bx:.5,bt:.5,open:1.90},
 ()=>notch(dunes(1600,1040,['#0b2a4a','#2f6f9f','#f2b880'],[['#1c5d8c','#0d3557'],['#e98a5b','#8a3b3f'],['#13486d','#0a2338'],['#f0a968','#a44a3f'],['#0c2f4c','#061522']],2)));
lap('dell-xps-14',{W:32.0,D:21.6,tb:.85,R:.75,body:'#92969b',deck:'#9a9da2',rough:.36,kw:15.3,kd:5.0,kz:-3.7,pw:6.6,pd:4.0,pz:6.0,noPad:1,gap:.035,key:'#7c7f85',legend:'#f3f4f5',well:'#5d6065',chin:.45,bx:.35,bt:.55,rim:.10},
 ()=>dunes(1600,1000,['#0b0d10','#1b2228','#39464f'],[['#2c3a42','#151c21'],['#b9793e','#6a3d1f'],['#1c272e','#0c1114'],['#6f7f88','#333e45'],['#10171b','#050709']],8));
lap('lenovo-ideapad-slim-5',{W:31.2,D:22.1,tb:.95,R:.9,body:'#767c84',deck:'#7d838b',kw:13.9,kd:5.1,kz:-3.6,pw:6.0,pd:3.8,pz:6.3,key:'#373b43',well:'#5c626b',legend:'#e4e6ea',chin:1.35,bt:.75,bx:.5},
 ()=>petals(1600,1000,['#dfe7ee','#b9c8d6'],[['#7fb0d8','#2c5f8f'],['#a7cbe4','#3f7cae'],['#5d95c4','#1f4c79'],['#8dbbdc','#326a9b'],['#6ea3cd','#275a88'],['#b7d5e9','#4a86b6']]));
lap('acer-swift-go-14',{W:31.3,D:21.8,tb:.85,R:.8,body:'#8f9398',deck:'#96999e',rough:.34,kw:13.8,kd:5.0,kz:-3.7,pw:6.3,pd:4.0,pz:6.1,key:'#7d8187',legend:'#141517',well:'#686c72',chin:1.0,bt:.6,bx:.45},
 ()=>dunes(1600,1000,['#f6e6cf','#f0c08a','#d9824f'],[['#d9713f','#93401f'],['#7a3520','#3b170e'],['#e09a55','#a4552a'],['#4a1f14','#1f0c07']],7));
lap('asus-vivobook-15',{W:35.9,D:23.2,tb:1.0,R:.9,body:'#27344a',deck:'#2b3950',rough:.5,metal:.35,kw:16.4,kd:5.2,kz:-3.9,px:-1.2,pw:6.2,pd:3.7,pz:6.7,key:'#1b2537',well:'#1a2436',legend:'#cbd4e2',chin:1.6,bt:.75,bx:.55},
 ()=>dunes(1600,900,['#bfe3e0','#6fb7bd','#2f7f8f'],[['#4aa3a8','#1e5f6e'],['#f3d9a4','#c99a5a'],['#2b7f8c','#124553'],['#f7e3b8','#d8a765'],['#17525f','#0a2b36']],5),WIDEKEYS,{cam:[.40,.30,124]});
lap('hp-pavilion-15',{W:36.0,D:23.4,tb:1.0,R:1.0,body:'#93979c',deck:'#9a9da2',rough:.38,kw:16.5,kd:5.2,kz:-3.7,px:-1.2,pw:6.2,pd:3.7,pz:6.8,key:'#83878c',well:'#6c7076',legend:'#141517',chin:1.7,bt:.75,bx:.6},
 ()=>petals(1600,900,['#0f2a24','#1f4a3c'],[['#e8c88a','#b98544'],['#3f8f6d','#1c4f3e'],['#f2e2b8','#cfa763'],['#2b6e55','#12382c'],['#d9a55f','#96602c'],['#5aa583','#235c47']]),WIDEKEYS,{cam:[.40,.30,124]});
lap('razer-blade-14',{W:31.1,D:22.8,tb:1.15,R:.45,f:.12,body:'#0c0d0e',deck:'#101112',rough:.46,kw:12.6,kd:5.1,kz:-3.5,pw:7.0,pd:4.4,pz:6.4,key:'#0a0a0b',well:'#050505',legend:'#7dff8a',rgb:true,glow:'#0b2a12',chin:.9,bt:.6,bx:.35},
 ()=>dunes(1600,1000,['#020403','#06120b','#0b2416'],[['#0f3d24','#04140b'],['#2fbf62','#0c4a26'],['#0a2817','#030b06'],['#48d97c','#126232'],['#061a0f','#010302']],2));
lap('surface-laptop-go-3',{W:27.8,D:20.6,tb:.95,R:.95,body:'#8c9686',deck:'#949e8d',rough:.42,metal:.7,kw:12.6,kd:4.8,kz:-3.4,pw:5.6,pd:3.7,pz:5.7,key:'#808a79',well:'#667060',legend:'#1d211b',chin:.95,bt:.7,bx:.5},
 ()=>dunes(1600,1080,['#eef0e6','#d5dcc6','#b9c6a6'],[['#a9bb92','#6f8763'],['#e6d7ae','#c2a56f'],['#7c9671','#486044'],['#f0e6c8','#d1b985'],['#46604a','#233428']],6),LAPKEYS,{cam:[.40,.30,104],tgt:[.4,8.2,-1.2]});
// ---------- phones: the back in front, the screen behind it ----------
const PH={fam:'phone',cam:[0,.06,64],tgt:[.6,7.4,0],fov:17.5};
const phone=(id,p,scr,over={})=>{const h=p.H/2,m=a=>a.map(l=>[-l[0],...l.slice(1)]);p={...p,lens:m(p.lens),flash:m(p.flash),plate:p.plate&&[-p.plate[0],...p.plate.slice(1)],flip:'-',same:p.flip==='-'};SCENES[id]={...PH,...over,tgt:[.6,h-.08,0],p:{f:.13,poses:[[-2.7*p.W/7.15,h,1.6,.42],[3.5*p.W/7.15,h,-2.2,3.52]],...p},tex:async()=>({a:scr(),b:p.backTex?p.backTex():undefined})}};
const ps=(wall,o)=>()=>phoneScreen(900,1900,wall(),o);
phone('iphone-16-pro',{W:7.15,H:14.96,T:.83,R:1.35,frame:'#b9b2a8',back:'#cfc8bd',backRough:.45,backCoat:.12,bez:.16,frameRough:.34,plate:[1.62,5.42,1.78,1.80,1.0,.17,.09],plateC:'#c9c2b7',plateRough:.12,plateCoat:.9,blend:.10,ring:'#a29b91',
 lens:[[2.42,6.28,.73,.32],[2.42,4.55,.73,.32],[.78,5.42,.73,.32]],flash:[[.78,6.62,.22],[.78,4.22,.22,17],[1.3,6.86,.04,17]]},
 ps(()=>dunes(900,1900,['#2b1e1a','#7a4a34','#e0a06a'],[['#c9743f','#5a2a1c'],['#f0b070','#9a4a2c'],['#8a4a2e','#2e1510'],['#e9b98a','#a55a38'],['#5a2c1e','#150a08']],4),{island:1}));
phone('iphone-15',{W:7.16,H:14.76,T:.78,R:1.3,frame:'#e6bfc4',back:'#f3cfd3',backRough:.5,backCoat:.08,bez:.21,frameRough:.42,plate:[1.60,5.50,1.62,1.62,.95,.14,.08],plateC:'#eec6cb',plateRough:.14,plateCoat:.9,blend:.10,ring:'#d9adb3',
 lens:[[2.30,6.18,.74,.28],[.92,4.82,.74,.28]],flash:[[.92,6.18,.20],[1.6,5.5,.04,17]]},
 ps(()=>petals(900,1900,['#5b1f38','#a63f5f'],[['#f3a6b2','#c95c78'],['#fbd3cf','#e88f97'],['#e27a90','#9a3556'],['#fde3da','#f0a9a4'],['#cf5f7d','#7d2747']],.5,1.05),{island:1}));
phone('galaxy-s24-ultra',{W:7.9,H:16.23,T:.86,R:.32,f:.16,frame:'#8f8b86',back:'#9b9792',backRough:.48,backCoat:.06,bez:.17,bezY:.2,flip:'-',ring:'#6e6b67',
 lens:[[2.75,6.70,.78,.24],[2.75,4.85,.78,.24],[2.75,3.0,.78,.24],[1.02,5.95,.50,.2],[1.02,3.75,.50,.2]],flash:[[1.02,6.95,.17],[1.02,4.85,.15,17]]},
 ps(()=>dunes(900,1900,['#1d1c1b','#4a4540','#a58d6b'],[['#c79a5f','#7d5528'],['#6e6a66','#34312e'],['#e2bd86','#a87843'],['#4a4643','#1d1b19'],['#c29158','#74491f']],3),{punch:1}));
phone('galaxy-a55',{W:7.74,H:16.11,T:.82,R:1.05,frame:'#b7c7d6',back:'#cfe0ee',backRough:.16,backCoat:.9,bez:.24,bezY:.27,flip:'-',ring:'#a9bccd',
 lens:[[2.55,6.55,.72,.20],[2.55,4.75,.72,.20],[2.55,3.05,.62,.20]],flash:[[1.35,6.55,.20]]},
 ps(()=>petals(900,1900,['#0f2f5c','#2f7fc0'],[['#7fd0f0','#2e86c1'],['#b9e6f7','#4fa8d8'],['#5bb5e6','#1d5f9c'],['#d5f0fa','#6cbde4'],['#4a9fd6','#174f86']],.5,1.05),{punch:1}));
phone('pixel-9',{W:7.2,H:15.28,T:.80,R:1.15,frame:'#b9d3bf',back:'#cfe3cf',backRough:.18,backCoat:.85,bez:.20,flip:'-',plate:[0,5.05,2.98,.86,.86,.24,.10],plateC:'#0b0c0d',plateRough:.12,plateCoat:1,blend:.02,ring:'#17181a',
 lens:[[1.95,5.05,.60,.03],[.55,5.05,.60,.03]],flash:[[-1.65,5.05,.22],[-2.25,5.05,.09,17]]},
 ps(()=>dunes(900,1900,['#12332a','#2f6b55','#9fcfae'],[['#6fae8b','#2b6b51'],['#f0dfa6','#c6a65a'],['#2f7259','#123c2f'],['#b9dcb9','#5f9d7c'],['#143f32','#071a14']],5),{punch:1}));
phone('xiaomi-14t',{W:7.51,H:16.05,T:.78,R:1.1,frame:'#6f8296',back:'#7f94a8',backRough:.42,backCoat:.12,bez:.17,flip:'-',plate:[1.72,5.62,1.74,1.74,.72,.20,.09],plateC:'#66798c',plateRough:.14,plateCoat:.9,blend:.08,ring:'#3f4a55',
 lens:[[2.52,6.42,.66,.20],[.92,6.42,.66,.20],[2.52,4.82,.66,.20]],flash:[[.92,4.82,.36],[1.72,5.62,.10,17]]},
 ps(()=>dunes(900,1900,['#0d1b2a','#274b6d','#8fb8d6'],[['#3f6f97','#1b3a57'],['#a9cbe2','#4f86ad'],['#1d3f5e','#0b1c2d'],['#7ba9cb','#2f5f86'],['#0f2438','#050d16']],6),{punch:1}));
phone('oneplus-12r',{W:7.53,H:16.33,T:.88,R:1.0,frame:'#7fa9cf',back:'#8fb9dd',backRough:.2,backCoat:.8,bez:.17,flip:'-',plate:[1.25,5.30,2.22,2.22,2.2,.22,.10],plateC:'#7ea8cc',plateRough:.16,plateCoat:.8,blend:.08,ring:'#0f1215',
 lens:[[2.02,6.05,.74,.10],[.42,6.05,.66,.10],[2.02,4.50,.60,.10]],flash:[[.42,4.50,.34]]},
 ps(()=>petals(900,1900,['#081226','#123a7a'],[['#2f7fe0','#123f8c'],['#9fd4ff','#3f8fdc'],['#1c58ad','#0a2659'],['#d9efff','#75b6ec'],['#2468bf','#0d3070']],.5,1.05),{punch:1}));
// ---------- tablets ----------
const tab=(id,p,scr,over={})=>SCENES[id]={fam:'phone',cam:[0,.07,112],fov:17.5,tgt:[.4,p.H/2-.2,0],...over,p:{f:.11,btn:.6,...p},tex:async()=>({a:scr()})};
tab('ipad-air-11-m2',{W:17.85,H:24.76,T:.61,R:1.25,frame:'#9fb4c8',back:'#a9bed1',backMetal:.9,backRough:.42,backCoat:0,bez:.88,ring:'#8299ae',lens:[[-7.35,10.85,.72,.12]],flash:[],poses:[[3.6,12.38,2.2,Math.PI+.30],[-6.4,12.38,-4.2,.30]]},
 ()=>tabletScreen(1300,1800,petals(1300,1800,['#0f2747','#3a6ea5'],[['#4f8fd0','#1e4e8c'],['#bcdaf2','#5d9bd3'],['#2f69a8','#123a69'],['#dcecf8','#86b7e0'],['#3f7fc2','#173f76']],.5,1.08)));
tab('ipad-10th-gen',{W:17.95,H:24.86,T:.70,R:1.25,frame:'#ecc84f',back:'#f2d05c',backMetal:.75,backRough:.44,backCoat:0,bez:1.0,ring:'#d9b43f',lens:[[-7.35,10.85,.60,.10]],flash:[],poses:[[3.6,12.43,2.2,Math.PI+.30],[-6.4,12.43,-4.2,.30]]},
 ()=>tabletScreen(1300,1800,dunes(1300,1800,['#5b1a3a','#b8433f','#ff9d4d'],[['#ff8a3c','#d9542b'],['#ffd25e','#f29a2e'],['#e4573d','#9c2f3a'],['#ffbf4a','#e8792f'],['#a5304a','#571a3a']],1)));
const pen=(x,z,len,r,rot0,c)=>({more:`{ vec3 k=p-vec3(${F(x)},${F(r)},${F(z)}); k.xz*=rot(${F(rot0)}); float d=caps(k,vec3(-${F(len/2)},0,0),vec3(${F(len/2)},0,0),${F(r)}); float tip=length(k.yz)-mix(.10,${F(r)},clamp((k.x+${F(len/2+.9)})/1.5,0.,1.)); add(max(d,tip)*.8,31,k); }`,moreMat:`if(i==31){ if(q.x<-${F(len/2-.15)}) return Mat(vec3(.03),.5,0.,.1,vec3(0)); return Mat(${v3(c)},.35,.2,.3,vec3(0)); }`});
tab('galaxy-tab-s9-fe',{upright:1,W:16.58,H:25.43,T:.65,R:.95,frame:'#b9cfc3',back:'#c7dbd0',backMetal:.7,backRough:.42,backCoat:0,bez:.95,ring:'#9fb8ab',lens:[[-7.1,11.5,.52,.10]],flash:[],poses:[[1.2,8.35,.6,Math.PI-.20,-.14,-Math.PI/2],[-3.6,8.9,-5.4,.16,.10,Math.PI/2]],...pen(3.5,8.6,14.2,.42,-.10,'#c7dbd0')},
 ()=>turn(tabletScreen(1800,1170,dunes(1800,1170,['#0d2f2b','#24685a','#8cc9b0'],[['#4fa58a','#1f5f4e'],['#f1e0ae','#c79f58'],['#23705d','#0e3a2f'],['#b9e2cf','#5fa88f'],['#0f3b31','#051713']],5))),{tgt:[-.6,8.0,0],cam:[0,.13,118]});
tab('lenovo-tab-p12',{upright:1,W:19.1,H:29.3,T:.69,R:1.1,frame:'#6e747b',back:'#7d838a',backMetal:.8,backRough:.42,backCoat:0,bez:.72,ring:'#5a6067',lens:[[-8.2,13.3,.62,.12]],flash:[],poses:[[1.2,9.6,.6,Math.PI-.20,-.14,-Math.PI/2],[-4.0,10.2,-6.0,.16,.10,Math.PI/2]],...pen(3.8,9.6,15.2,.44,-.10,'#8b9198')},
 ()=>turn(tabletScreen(1800,1170,dunes(1800,1170,['#0d1a2c','#1f3f5c','#5d8aa3'],[['#2f5d7c','#143046'],['#e9a35b','#a55a2e'],['#1b3c55','#0b1b2a'],['#f3c58a','#c27a3e'],['#0e2233','#050c14']],3))),{tgt:[-.6,9.2,0],cam:[0,.13,134]});
// ---------- over-ear headphones ----------
const HP={fam:'over',cam:[.60,.13,78],tgt:[0,2.4,0],fov:19.5,ground:-5.0};
const HB={cr:[4.0,4.9],ct:2.7,fil:1.25,cx:7.6,br:7.9,by:2.3,sy:.94,pad:1.25,padr:1.12,tilt:-.09,toe:.10,bw:1.55,bw2:.62,bt:.68};
SCENES['sony-wh-1000xm5']={...HP,ground:-4.75,p:{...HB,body:'#1d1d20',padC:'#161618',rough:.44,coat:.12,cr:[3.9,4.7],ct:2.6,fil:1.2,pad:.95,padr:.88,bw:1.5,bw2:.5,bt:.62,ae:1.30,cap:`if(q.z>.30&&q.z<.37) return Mat(vec3(.003),.5,0.,0.,vec3(0)); if(length(q.xy-vec2(0,2.9))<.12&&q.z>2.) return Mat(vec3(.55,.30,.18),.3,1.,0.,vec3(0));`}};
SCENES['bose-qc-ultra']={...HP,ground:-4.85,p:{...HB,cr:[3.7,4.8],ct:2.2,fil:.95,pad:.95,padr:.90,body:'#c9c3b7',padC:'#bdb6a9',bandC:'#c9c3b7',rough:.42,coat:.15,bw:1.6,bw2:.8,bt:.72,ae:1.36,armC:'#b9b4aa',armM:1,yoke:[.10,1.05,.13,.42,-.3],cap:`if(q.z>.42&&q.z<.49) return Mat(vec3(.16,.15,.14),.4,0.,0.,vec3(0)); if(q.z>1.9&&abs(oval(q.xy,CR-1.25))<.035) return Mat(vec3(.3,.29,.27),.3,1.,0.,vec3(0));`}};
SCENES['jbl-tune-770nc']={...HP,ground:-4.05,p:{...HB,cr:[3.45,4.0],ct:2.0,fil:.55,pad:.95,padr:.85,body:'#24407a',padC:'#1b3059',bandC:'#24407a',rough:.5,coat:.10,bw:1.25,bw2:.85,bt:.50,by:1.9,sy:.93,ae:1.35,armC:'#1b3059',cap:`if(q.z>1.8){ float o=oval(q.xy,CR-1.0); if(abs(o)<.05) return Mat(vec3(.45,.55,.78),.25,1.,0.,vec3(0)); if(o<0.) return Mat(body*.72,.35,.3,.3,vec3(0)); } if(q.z>.42&&q.z<.49) return Mat(vec3(.005),.5,0.,0.,vec3(0));`}};
SCENES['sennheiser-hd-560s']={...HP,ground:-5.2,p:{...HB,cr:[4.1,5.1],ct:1.7,fil:.40,pad:1.05,padr:1.0,body:'#131416',padC:'#2a2b2f',bandC:'#161719',rough:.55,coat:.06,bw:1.75,bw2:1.0,bt:.80,ae:1.36,armC:'#1b1c1f',yoke:[.30,.95,.20,.36,-.4],
 cap:`if(q.z>1.45){ float o=oval(q.xy,CR-.85); if(o<0.){ vec2 h=q.xy*vec2(2.5,2.9); h.x+=.5*mod(floor(h.y),2.); float r=length(fract(h)-.5); if(r<.36) return Mat(vec3(.003),.8,0.,0.,vec3(0)); return Mat(vec3(.20,.21,.23),.35,.8,0.,vec3(0)); } if(o<.12) return Mat(vec3(.10,.22,.42),.25,1.,0.,vec3(0)); }`,
 pre:tube('wire',[[7.9,-4.6,.4],[8.0,-4.95,1.2],[7.0,-5.04,4.2],[2.5,-5.04,6.2],[-3.0,-5.04,5.4],[-8.0,-5.04,6.8],[-12.5,-5.04,6.0]],.15),more:`add(wire(p),26,p);`}};
// ---------- watches ----------
const WC={fam:'watch',cam:[-.52,.16,46],tgt:[0,0,-1.4],fov:13.4};
SCENES['apple-watch-series-10']={...WC,ground:-3.05,p:{W:3.7,H:4.3,R:1.12,T:.97,f:.42,case:'#1d1d1f',rough:.10,coat:.7,metal:.4,bezel:.10,gh:.13,gf:.12,az:2.95,ay:2.9,lz:2.35,bw:1.28,bw2:1.15,bth:.16,band:'#1a1a1c',
 parts:`{ vec3 c=p-vec3(-1.92,.72,-.02); add(cyl(c.zyx,.36,.17,.05),4,c.zyx); vec3 s=p-vec3(-1.86,-.75,-.02); add(slab(s.yzx,vec2(.52,.16),.15,.05,.03),1,vec3(9)); }`,btn:'#3a3a3d',bandMat:`if(q.y<-1.9&&q.z>-1.8){ float a=fract(q.z*1.6)-.5; }`},tex:async()=>({a:faceApple()})};
SCENES['galaxy-watch7']={...WC,ground:-3.2,p:{round:2.2,T:.95,f:.16,case:'#b9c2b8',rough:.26,bezel:.22,gh:.12,gf:.08,az:2.95,ay:3.05,lz:2.45,bw:1.12,bw2:1.0,bth:.17,band:'#3f5a4a',
 parts:`{ for(int k=0;k<2;k++){ float a=k==0?.5:-.5; vec3 c=p-vec3(-2.2*cos(a),2.2*sin(a),-.02); c.xy*=rot(a); add(slab(c.yzx,vec2(.42,.14),.13,.09,.04),4,c); } }`},tex:async()=>({a:faceGalaxy()})};
SCENES['garmin-forerunner-265']={...WC,ground:-3.3,p:{round:2.3,T:1.2,f:.24,case:'#1b1d20',rough:.45,metal:0,coat:.12,bezel:.24,gh:.06,gf:.03,az:3.0,ay:3.15,lz:2.5,bw:1.2,bw2:1.05,bth:.19,band:'#b9bdbf',
 parts:`{ for(int k=0;k<5;k++){ float a=k==0?.52:k==1?0.:k==2?-.52:k==3?2.62:3.66; vec3 c=p-vec3(-2.32*cos(a),2.32*sin(a),-.02); c.xy*=rot(a); add(slab(c.yzx,vec2(.34,.15),.14,.10,.05),k==0?5:4,c); } }`,btn:'#8d9298',accent:'#35b6d6',caseMat:`if(q.z>.45&&length(q.xy)>2.06&&length(q.xy)<2.16) return Mat(vec3(.09,.45,.60),.35,.2,.3,vec3(0));`},tex:async()=>({a:faceGarmin()})};
SCENES['fitbit-charge-6']={...WC,ground:-2.75,p:{W:1.86,H:3.7,R:.62,T:1.02,f:.32,case:'#c9b79a',rough:.24,bezel:.09,gh:.12,gf:.10,az:2.7,ay:2.6,lz:2.15,bw:.90,bw2:.86,bth:.15,band:'#f0826e'},cam:[-.52,.16,42],tex:async()=>({a:faceFitbit()})};

// ---------- earbuds ----------
const BUDS=o=>({cam:[.10,.17,58],tgt:[.55,2.35,0],fov:12.6,ground:0,exp:o.exp||.9,glsl:`
void bud(vec3 p,float sx,float a){ p.x*=sx; p.xz*=rot(a); float s=1.42; vec3 q=p/s;
  if(!exact&&length(q-vec3(0,-.9,0))>2.6){ gd=min(gd,(length(q-vec3(0,-.9,0))-2.3)*s); return; }
  float h=ell(q,vec3(.86,.80,.78)); ${o.blade?`vec3 b=q-vec3(-.34,-1.35,.16); b.xz*=rot(.55); vec2 t=vec2(abs(b.x),b.z); float tri=max(dot(t,normalize(vec2(.80,.60)))-.12,-b.z-.19); float st=max(tri,abs(b.y)-1.08)-.07; add(st*s*.9,5,b); float nk=caps(q,vec3(-.1,-.1,0),vec3(-.32,-.75,.05),.36); h=smin(h,nk,.35);`:`float st=caps(q*vec3(1,1,1.0),vec3(-.36,-.2,.05),vec3(-.46,-2.22,.05),.27); h=smin(h,st,.42);`}
  add(h*s,1,q); vec3 n=normalize(vec3(.72,-.06,.62)); float c=dot(q,n),r=length(q-c*n);
  float rr=mix(.62,.34,smoothstep(.72,1.42,c)); vec2 w=vec2(r-rr+.06,abs(c-1.06)-.30); add((min(max(w.x,w.y),0.)+length(max(w,0.))-.06)*s*.7,2,vec3(r,c,0)); }
void scene(vec3 p){ vec3 c=p-vec3(-2.9,2.30,-1.2); c.xz*=rot(.16); float b=slab(c,vec2(${o.W}/2.,${o.H}/2.),${o.R},${o.T}/2.,${o.fil}); add(b,3,c);
  bud(p-vec3(3.05,3.55,1.6),1.,-.10); bud(p-vec3(6.15,3.55,.1),-1.,.55); }
Mat material(int i,vec3 q,vec3 n){ vec3 w=${v3(o.c)};
  if(i==3){ float y=q.y-${F(o.seam)}; if(abs(y)<.022) return Mat(w*.16,.5,0.,0.,vec3(0)); ${o.lid||''} if(q.z>.8&&length(q.xy-vec2(0,${F(o.seam-.62)}))<.075) return Mat(vec3(.02,.2,.05),.4,0.,.3,vec3(.10,.75,.28)); return Mat(w,${F(o.rough||.3)},${F(o.metal||0)},${F(o.coat??.9)},vec3(0)); }
  if(i==2){ if(q.y>1.33&&q.x<.22) return Mat(vec3(.02),.6,.4,0.,vec3(0)); return Mat(${v3(o.tip)},.45,0.,.25,vec3(0)); }
  if(i==5){ if(abs(q.x)<.05&&q.z>.05) return Mat(vec3(.6),.4,0.,.5,vec3(.75,.85,1.)); return Mat(${v3(o.blade||'#999999')},.26,1.,0.,vec3(0)); }
  ${o.budMat||''} return Mat(${v3(o.bud||o.c)},${F(o.brough||.25)},${F(o.bmetal||0)},.9,vec3(0)); }`});
SCENES['airpods-pro-2']=BUDS({W:'6.06',H:'4.52',R:'2.05',T:'2.3',fil:'1.02',c:'#b9bbbf',tip:'#a9acb1',seam:.78,budMat:`if(q.y<-2.36) return Mat(vec3(.55),.25,1.,0.,vec3(0)); vec2 g=vec2(q.x*.8+q.z*.6,q.y-.18); if(q.z>0.&&length((g-vec2(-.05,.22))*vec2(1.,2.1))<.20) return Mat(vec3(.012),.6,0.,0.,vec3(0)); if(q.z>.2&&abs(q.x+.40)<.05&&abs(q.y+1.35)<.32) return Mat(vec3(.30),.4,0.,.3,vec3(0));`});
SCENES['galaxy-buds3-pro']=BUDS({W:'5.2',H:'4.75',R:'1.25',T:'2.5',fil:'.62',c:'#85898f',rough:.34,metal:.55,coat:.35,tip:'#4a4d52',seam:.95,blade:'#8d9197',bud:'#7d8187',bmetal:.5,lid:`if(y>0.) return Mat(vec3(.045,.05,.055),.12,0.,1.,vec3(0));`});
// ---------- mouse ----------
SCENES['logitech-mx-master-3s']={cam:[.78,.50,60],tgt:[.3,1.9,.2],fov:15.2,ground:0,shadow:.6,glsl:`
void scene(vec3 p){
  float a=ell(p-vec3(-.5,.2,-2.1),vec3(3.55,4.75,4.5)),b=ell(p-vec3(-.75,-.4,2.2),vec3(3.25,3.7,4.6)); float d=smin(a,b,2.6);
  float wing=ell(p-vec3(2.7,.1,-1.3),vec3(2.35,1.55,3.9)); d=smin(d,wing,1.5);
  d=smax(d,-ell(p-vec3(4.85,3.15,-.8),vec3(2.35,2.15,4.3)),.9); d=smax(d,.12-p.y,.35);
  float gr=box2(vec2(p.x+.72,p.y-3.0),vec2(.62,3.),.3); float slot=max(gr,box2(vec2(p.z-3.35,p.y-3.2),vec2(1.75,1.6),.5)); float dd=smax(d,-slot,.10);
  add(dd*.8,1,p); add(max(d+.14,slot-.05)*.8,6,p);
  vec3 w=p-vec3(-.72,2.55,3.7); add(cyl(w.zyx,1.12,.40,.10)-.02*smoothstep(-.2,.2,cos(atan(w.y,w.z)*52.))*step(abs(w.x),.34),2,w);
  vec3 k=p-vec3(-.72,3.62,1.95); k.yz*=rot(-.10); add(slab(k.xzy,vec2(.36,.36),.12,.16,.06),4,k);
  vec3 t=p-vec3(2.42,2.78,1.45); t.xy*=rot(-.55); add(cyl(t.zxy.xzy,.62,.30,.08)*.9,3,t);
}
Mat material(int i,vec3 q,vec3 n){ vec3 c=${v3('#2b2d30')};
  if(i==2){ float g=cos(atan(q.y,q.z)*52.); return Mat(abs(q.x)<.34?vec3(.42)*(.55+.45*g):vec3(.5),.24,1.,0.,vec3(0)); } if(i==3) return Mat(vec3(.45),.24,1.,0.,vec3(0)); if(i==4) return Mat(vec3(.03),.4,0.,.3,vec3(0)); if(i==6) return Mat(vec3(.008),.6,0.,.1,vec3(0));
  if(q.z>.9&&abs(q.x+.72)<.035&&q.y>1.2) return Mat(vec3(.004),.6,0.,0.,vec3(0));
  float r=ell(q-vec3(4.85,3.15,-.8),vec3(2.35,2.15,4.3)); if(r<.22){ float u=q.z*1.35+q.y*.55; float w=abs(fract(u)-.5); for(int k=0;k<2;k++){ float z0=k==0?-.75:.75; if(abs(q.z-z0+.3)<.62&&abs(q.y-2.55)<.24) return Mat(vec3(.055),.35,0.,.35,vec3(0)); } return Mat(c*(.60+.5*smoothstep(.12,.3,w)),.62,0.,.05,vec3(0)); }
  return Mat(c,.50,0.,.14,vec3(0)); }`};
// ---------- mechanical keyboard ----------
const K2ROWS=[[1,[1,'esc'],...'F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 prt del ☼'.split(' ').map(x=>[1,x])],[1,...L('` 1 2 3 4 5 6 7 8 9 0 - ='),[2,'back'],[1,'pgup']],[1,[1.5,'tab'],...L('Q W E R T Y U I O P [ ]'),[1.5,'\\'],[1,'pgdn']],[1,[1.75,'caps'],...L("A S D F G H J K L ; '"),[2.25,'enter'],[1,'home']],[1,[2.25,'shift'],...L('Z X C V B N M , . /'),[1.75,'shift'],[1,'▴'],[1,'end']],[1,[1.25,'ctrl'],[1.25,'opt'],[1.25,'cmd'],[6.25,' '],[1,'cmd'],[1,'fn'],[1,'ctrl'],[1,'◂'],[1,'▾'],[1,'▸']]];
SCENES['keychron-k2']={cam:[.34,.60,108],tgt:[.2,.9,.4],fov:16.6,ground:0,glsl:`
const vec2 KH=vec2(15.2,5.72);
void scene(vec3 p){ vec3 q=vec3(p.x,p.z,p.y-1.05); q.yz*=rot(-.045); float b=slab(q,vec2(15.75,6.3),.75,1.0,.12); float well=slab(q-vec3(0,0,1.0),KH+.10,.25,.55,.03); add(max(b,-well),1,q);
  float z=q.z-.62; float kb=slab(q-vec3(0,0,1.0),KH+.2,.2,1.1,.02); if(kb>.35){ gd=min(gd,kb); return; }
  vec2 u=q.xy/KH*.5+.5; vec4 k=texelFetch(uKeys,ivec2(clamp(u,0.,.9999)*vec2(1024,256)),0); vec2 c=(k.xy+k.zw)*.5,h=(k.zw-k.xy)*.5,l=q.xy-c;
  float t=clamp(z/.95,0.,1.); float bow=.05*(1.-clamp(l.x*l.x/max(h.x*h.x,.01),0.,1.)); float d=slab(vec3(l,z-.45+bow*.5),h-.055-.17*t,.16,.45-bow*.5,.07)*.86; float edge=max(min(h.x-abs(l.x),h.y-abs(l.y)),0.)+.05; if(k.z<=k.x) d=1e3; if(z>1.1) d=max(d,z-1.05); add(min(d,1e2),4,vec3(q.xy,z)); if(d>edge) gd=min(gd,edge); }
vec3 hue(float h){ return clamp(abs(mod(h*6.+vec3(0,4,2),6.)-3.)-1.,0.,1.); }
Mat material(int i,vec3 q,vec3 n){ if(i==1){ if(q.z<.75&&abs(q.x)<15.3&&abs(q.y)<5.85&&q.z>.3) return Mat(vec3(.02),.6,0.,0.,hue(q.x/34.+.5+q.y*.01)*.75); return Mat(${v3('#34373b')},.40,.75,0.,vec3(0)); }
  vec2 u=q.xy/KH*.5+.5; vec4 t=texture(uTexB,vec2(u.x,1.-u.y)),c=texture(uTexC,vec2(u.x,1.-u.y)); vec3 k=pow(c.rgb,vec3(2.2))*.62; if(n.y<.55&&n.z<.99) return Mat(k*.9,.55,0.,.08,hue(q.x/34.+.5)*.10*smoothstep(.6,0.,q.z)); return Mat(mix(k,vec3(.72),t.a*.95),.55,0.,.10,vec3(0)); }`,
 tex:async()=>{const r=keys(15.2,5.72,K2ROWS,{color:'#fff',size:1.0,weight:600});const[c,g]=C(2048,Math.round(2048*5.72/15.2));const sx=2048/30.4,u=30.4/16,rh=11.44/6;g.fillStyle='#3b3e43';g.fillRect(0,0,c.width,c.height);const mod='#71757b';K2ROWS.forEach((row,j)=>{let x=0;row.slice(1).forEach(k=>{const w=k[0]*u;const m=k[1].trim().length>1&&!/^F([1-4]|9|1[0-2])$/.test(k[1])||['☼','\\','◂','▾','▸','▴'].includes(k[1]);g.fillStyle=k[1]==='esc'?'#d8562a':m?mod:'#3b3e43';g.fillRect(x*sx,j*rh*sx,w*sx+1,rh*sx+1);x+=w;});});return{...r,c}}};
// ---------- power bank ----------
SCENES['anker-737-powerbank']={cam:[-.62,.36,74],tgt:[0,7.4,0],fov:15.4,ground:0,glsl:`
void scene(vec3 p){ vec3 q=vec3(p.x,p.z,p.y-7.8); float b=slab(q,vec2(2.75,2.5),1.05,7.78,.22);
  vec3 t=q-vec3(0,0,7.78); float c1=slab(t-vec3(-1.15,.0,0),vec2(.17,.47),.165,.6,.01),c2=slab(t-vec3(-.15,.0,0),vec2(.17,.47),.165,.6,.01),a=slab(t-vec3(1.15,.0,0),vec2(.30,.68),.05,.6,.01); float ports=min(min(c1,c2),a); add(max(b,-ports),1,q);
  add(max(min(slab(t-vec3(-1.15,0,-.3),vec2(.05,.33),.05,.25,.01),slab(t-vec3(-.15,0,-.3),vec2(.05,.33),.05,.25,.01)),b-.1),4,q); add(slab(t-vec3(1.05,0,-.32),vec2(.09,.58),.02,.25,.01),5,q);
  add(slab(vec3(p.x,p.y-11.2,p.z-2.5),vec2(1.72,2.55),.45,.045,.02),2,vec3(p.x,p.y-11.2,p.z)); add(slab(vec3(p.x+2.75,p.y-11.6,p.z).zyx,vec2(.38,.85),.36,.07,.04),6,p); }
Mat material(int i,vec3 q,vec3 n){ if(i==2){ vec3 e=vec3(0); if(n.z>.5) e=texture(uTexA,q.xy/vec2(3.44,5.1)+.5).rgb; return Mat(vec3(.004),.2,0.,1.,e*e*1.2); } if(i==4) return Mat(vec3(.5,.42,.25),.3,1.,0.,vec3(0)); if(i==5) return Mat(vec3(.02,.12,.35),.5,0.,.2,vec3(0)); if(i==6) return Mat(vec3(.10),.3,1.,0.,vec3(0));
  if(q.z>7.7&&box2(q.xy,vec2(2.35,2.1),.8)<0.) return Mat(vec3(.010),.35,0.,.4,vec3(0)); float r=1.; if(q.z<5.6&&n.z<.5) r=.82+.18*smoothstep(.10,.22,abs(fract(q.z*1.9)-.5)); return Mat(${v3('#2b2d31')}*r,.42,.55,.10,vec3(0)); }`,
 tex:async()=>{const[c,g]=C(688,1020);g.fillStyle='#000';g.fillRect(0,0,688,1020);g.textAlign='center';g.fillStyle='#fff';g.font=`600 250px ${UI}`;g.fillText('86',310,400);g.font=`600 90px ${UI}`;g.fillText('%',520,400);g.fillStyle='#222a30';round(g,94,490,500,26,13);g.fill();g.fillStyle='#4fd1a1';round(g,94,490,430,26,13);g.fill();g.textAlign='left';g.font=`500 58px ${UI}`;g.fillStyle='#8d979e';g.fillText('Out',94,660);g.fillText('Left',94,770);g.textAlign='right';g.fillStyle='#fff';g.fillText('140 W',594,660);g.fillText('1 h 52',594,770);return{a:c}}};
// ---------- portable SSD ----------
SCENES['samsung-t7-ssd-1tb']={cam:[.30,.74,58],tgt:[-.3,.2,.2],fov:14.6,ground:0,glsl:tube('cord',[[-4.0,.42,-1.62],[-5.4,.42,-2.3],[-7.0,.3,-2.6],[-8.0,.2,-1.0],[-6.6,.2,2.2],[-3.2,.2,4.6],[1.2,.2,5.6],[4.6,.24,5.0]],.17)+`
void scene(vec3 p){ vec3 q=vec3(p.x-1.0,p.z,p.y-.41); q.xy*=rot(-.42); float b=slab(q,vec2(4.25,2.85),.62,.40,.13); add(b,1,q);
  vec3 c=q-vec3(-5.05,0,0); add(slab(c.yzx,vec2(.55,.30),.24,.80,.06),3,c); add(cord(p),2,p);
  vec3 e=p-vec3(5.55,.26,4.72); e.xz*=rot(-.36); add(slab(e.zyx,vec2(.55,.26),.22,.85,.06),3,e); add(slab((e-vec3(1.2,0,0)).zyx,vec2(.42,.13),.12,.45,.02),4,e); }
Mat material(int i,vec3 q,vec3 n){ if(i==2) return Mat(vec3(.012),.5,0.,.15,vec3(0)); if(i==3) return Mat(vec3(.02),.45,0.,.2,vec3(0)); if(i==4) return Mat(vec3(.55),.25,1.,0.,vec3(0));
  vec3 c=${v3('#2b4775')}; if(q.z>.36){ if(box2(q.xy-vec2(3.45,-2.05),vec2(.30,.30),.05)<0.) return Mat(vec3(.01),.3,0.,.8,vec3(.05,.35,.9)*.8); vec4 t=texture(uTexA,vec2(q.x/8.5+.5,.5-q.y/5.7)); c=mix(c,vec3(.75,.80,.88),t.a*.85); } return Mat(c,.36,.92,0.,vec3(0)); }`,
 tex:async()=>{const[c,g]=C(1700,1140);g.fillStyle='#fff';g.font=`600 120px ${UI}`;g.fillText('1 TB',130,1000);return{a:c}}};
// ---------- magnetic charger ----------
SCENES['apple-magsafe-charger']={cam:[.12,.70,58],tgt:[1.2,.2,.1],fov:15.6,ground:0,glsl:tube('cord',[[2.0,.25,-.6],[3.6,.22,-1.1],[5.6,.18,-1.5],[7.2,.18,.2],[5.6,.18,3.6],[1.0,.18,5.0],[-4.2,.18,4.2],[-6.6,.18,.8],[-5.6,.18,-3.0],[-1.0,.18,-4.7],[4.0,.18,-4.4],[7.4,.18,-3.6]],.145)+`
void scene(vec3 p){ vec3 q=vec3(p.x+.6,p.z,p.y-.30); float r=cyl(q,2.80,.28,.10); add(max(r,-cyl(q-vec3(0,0,.28),2.60,.06,.02)),1,q); add(cyl(q-vec3(0,0,.22),2.585,.05,.03),2,q);
  vec3 b=p-vec3(2.15,.27,-.62); b.xz*=rot(.31); add(slab(b.zyx,vec2(.24,.20),.19,.42,.05),3,b); add(cord(p),4,p);
  vec3 e=p-vec3(8.15,.24,-3.35); e.xz*=rot(-.36); add(slab(e.zyx,vec2(.52,.24),.22,.82,.06),3,e); add(slab((e-vec3(1.15,0,0)).zyx,vec2(.42,.13),.12,.45,.02),1,vec3(0)); }
Mat material(int i,vec3 q,vec3 n){ if(i==1) return Mat(vec3(.34,.35,.37),.22,1.,0.,vec3(0)); if(i==2){ float r=length(q.xy); float g=1.-.25*smoothstep(.03,.0,abs(r-1.62)); return Mat(${v3('#b9bbbe')}*g,.45,0.,.35,vec3(0)); } if(i==3) return Mat(${v3('#b4b6b9')},.35,0.,.4,vec3(0)); return Mat(${v3('#b9bbbd')},.5,0.,.2,vec3(0)); }`};
