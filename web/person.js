import * as T from './three.js'

// The rig is in portrait-space units. Each cross section has its own centre,
// width and depth. Joint-local geometry lets the feet, shoulders and head move independently.
const group=(p,x=0,y=0,z=0)=>{const g=new T.Group();g.position.set(x,y,z);p.add(g);return g}
const {sin,cos,pow,PI,exp,abs,max,min}=Math
const belly=(x,y,a,b)=>exp(-((x/a)**2+(y/b)**2))
const blend=(a,b,k)=>a+(b-a)*k
const silky=c=>new T.MeshStandardMaterial({color:c,roughness:.69,metalness:.09})
const cloth=silky(0x151e34), pants=silky(0x111827), leather=silky(0x0c0c13), ivory=silky(0xd5dbf3), skin=silky(0xc18161)
function solid(parent,geometry,mat,x=0,y=0,z=0){
 const m=new T.Mesh(geometry,mat);m.position.set(x,y,z);parent.add(m);return m
}
const sphere=new T.SphereGeometry(1,28,18)
function oval(p,m,x,y,z,w,h,d){
 const o=solid(p,sphere,m,x,y,z);o.scale.set(w,h,d);return o
}
function section(p,rows,mat,origin=0,project=null,segments=56,steps=3){
 const positions=[],indices=[],uv=[],params=[]
 // Spline through the measured contours, including the chin and crown.
 const line=rows.map(([y,w,d,z=0,x=0])=>[y,w,d,z,x])
 for(let i=0;i<line.length-1;i++){
  const b=line[i],c=line[i+1],a=line[i-1]||b,d=line[i+2]||c
  for(let j=0;j<steps;j++){
   const k=j/steps
   params.push(b.map((v,l)=>l===0?blend(v,c[l],k):.5*((2*v)+(-a[l]+c[l])*k+(2*a[l]-5*v+4*c[l]-d[l])*k*k+(-a[l]+3*v-3*c[l]+d[l])*k*k*k)))
  }
 }
 params.push(line.at(-1))
 for(const [r,row] of params.entries()){
  const [y,rx,rz,zc,xc]=row
  for(let s=0;s<segments;s++){
   const t=2*PI*s/segments,ct=cos(t),x=xc+max(.1,rx)*sin(t)
   const z=zc+max(.1,rz)*(ct<0?ct:pow(ct,.79))
   const [px,py,pz,u,v]=project?project(x,y,z,ct,r):[x,y,z,0,0]
   positions.push(px,origin-py,pz);uv.push(u/1024,1-v/1536)
   if(r){let a=(r-1)*segments+s,b=(r-1)*segments+(s+1)%segments
    indices.push(a,a+segments,b, b,a+segments,b+segments)}
  }
 }
 const geo=new T.BufferGeometry()
 geo.setAttribute('position',new T.Float32BufferAttribute(positions,3))
 geo.setAttribute('uv',new T.Float32BufferAttribute(uv,2))
 geo.setIndex(indices);geo.computeVertexNormals()
 return solid(p,geo,mat)
}
export async function person(parent){
 const portrait=await new T.TextureLoader().loadAsync('./gowtham.png')
 portrait.anisotropy=4
 const gaze={value:new T.Vector2()},blink={value:0},voice={value:0},reveal={value:1}
 // Project the character atlas onto the contoured mesh. Cool backlights
 // respond to the local normals and camera as the presenter turns.
 function atlas(kind){
  return new T.ShaderMaterial({
   uniforms:{art:{value:portrait},gaze,blink,voice,reveal,kind:{value:kind}},
   vertexShader:`
   uniform float kind,voice;
   varying vec3 n; varying vec2 tex; varying vec3 local;
   void main(){
     tex=vec2(uv.x*1024.,(1.-uv.y)*1536.);
     local=position;n=normalize(normalMatrix*normal);
     vec3 v=position;
     if(kind<0.5){
       float lower=smoothstep(555.,565.,tex.y);
       float jaw=exp(-pow(abs(tex.x-497.)/95.,2.))*lower*(1.-smoothstep(572.,720.,tex.y));
       v.y-=voice*jaw*11.;
       v.z-=voice*jaw*4.;
     }
     gl_Position=projectionMatrix*modelViewMatrix*vec4(v,1.);
   }`,
   fragmentShader:`
    varying vec3 n;varying vec2 tex;varying vec3 local;
    uniform sampler2D art;uniform vec2 gaze;uniform float kind,blink,voice,reveal;
    vec3 sampleAt(vec2 st){return texture2D(art,vec2(st.x/1024.,1.-st.y/1536.)).rgb;}
    void main(){
      vec2 p=tex;vec3 norm=normalize(n);
      vec3 c=sampleAt(p);
      if(kind<.5){
       float dx=min(abs(p.x-414.),abs(p.x-582.));
       float ey=p.y-399.+.003*dx*dx;
       float eye=(1.-smoothstep(16.,40.,dx))*(1.-smoothstep(6.,15.,abs(ey)));
       c=sampleAt(p-gaze*vec2(5.4,2.7)*eye);
       float mask=(1.-smoothstep(0.,4.,ey+16.-36.*blink))*(1.-smoothstep(34.,51.,dx))*(1.-smoothstep(14.,23.,abs(ey)));
       if(blink>.01&&mask>0.){
        float line=abs(ey+16.-23.*blink+.005*dx*dx);
        vec3 lid=mix(sampleAt(vec2(p.x,378.)),sampleAt(vec2(p.x,424.)),.42);
        lid*=.26+.74*smoothstep(0.,3.3,line);
        c=mix(c,lid,mask*smoothstep(.04,.28,blink));
       }
       float lip=1.-smoothstep(0.,65.,abs(p.x-497.));
       float cut=abs(p.y-561.+.00095*pow(abs(p.x-497.),2.));
       c=mix(c,vec3(.16,.064,.077),(1.-smoothstep(0.,.85,cut-lip*voice*4.))*smoothstep(.02,.32,voice)*lip);
       c=mix(c,vec3(.067,.051,.08),(1.-smoothstep(-105.,15.,local.z))*.76);
      }
      if(kind>.5)c=mix(c,vec3(.085,.104,.163),.92*(1.-smoothstep(310.,977.,local.y)));
      float shade=.48+.53*smoothstep(-.3,.94,dot(norm,normalize(vec3(-.36,.32,.87))));
      c*=shade;
      vec3 rim=mix(vec3(.34,.96,.99),vec3(.66,.58,1.),smoothstep(-.6,.6,norm.x));
      float outline=kind<.5?smoothstep(115.,173.,abs(local.x))+.82*(1.-smoothstep(203.,341.,p.y)):1.;
      c+=rim*pow(1.-max(0.,norm.z),3.)*.61*min(1.,outline);
      c+=rim*.055*max(0.,norm.y);
      float rnd=fract(sin(dot(floor(gl_FragCoord.xy*.6),vec2(16.881,37.113)))*4096.);
      if(rnd>reveal)discard;
      gl_FragColor=vec4(c,1.);
    }`})
 }
 const face=atlas(0),jacket=atlas(1),root=group(parent),hips=group(root,0,2200),spine=group(hips),head=group(spine,0,1940)
 const cranial=[
  [39,4,10,-38,2],[45,76,100,-40,4],[68,137,173,-35,0],[102,185,206,-28,-5],[153,217,227,-20,-9],
  [201,244,240,-17,-6],[240,235,235,-14,7],[269,235,236,-9,9],[327,218,234,-10,3],[375,207,222,-6,3],
  [407,191,222,-4,0],[449,184,218,0,-1],[490,181,201,13,-1],[537,180,184,27,-2],[571,173,166,44,-4],
  [597,167,156,54,-5],[622,150,139,67,-6],[648,126,119,82,-6],[671,101,93,105,-8],[697,74,73,127,-9],[711,49,52,147,-10],[719,16,21,173,-10],[720,.1,2,176,-10]]
 const cranium=section(head,cranial,face,560,(x,y,z,c)=>{
  const u=x+505,a=u-497
  if(c>0){
   const nose=58*belly(a,y-487,34,32)+42*belly(a,y-445,25,66)+18*belly(a,y-493,58,20)
   const cheeks=24*belly(abs(a)-100,y-469,58,58)
   const eyes=-14*belly(abs(a)-84,y-402,49,24)+16*belly(abs(a)-87,y-359,74,22)
   const mouth=27*belly(a,y-554,88,43)+12*belly(a,y-633,68,58)
   z+=(nose+cheeks+eyes+mouth)*min(1,c*2)
  }
  return [x,y,z,min(746,max(267,u)),y]
 },144,7)
 for(const side of [-1,1]){
  const ear=section(head,[[392,1,1],[405,25,16],[435,34,22],[468,29,21],[522,26,23],[548,16,11],[553,1,1]],face,560,(x,y,z)=>[side*(209-(y-415)*.11)+x,y,z+10,(side>0?716:297)+x,y],40,3)
  ear.rotation.y=side*.18
 }
 section(spine,[[540,128,104],[631,146,135],[677,157,149],[720,185,158],[767,243,179],[850,455,205],[906,511,220],[1000,530,245],[1170,503,275],[1460,443,237],[1830,410,226],[2190,431,239],[2400,431,235],[2440,422,232],[2441,1,4]],jacket,2500,(x,y,z,c)=>{
   const shirt=y<826&&abs(x)<154*(1-(y-677)/153)
   const tx=512+x*min(1,491/max(1,abs(x)))
   const ty=y>1530?1530-(y-1530)*.026:y
   const collar=12*belly(abs(x)-141,y-841,26,105)
   const lapel=18*belly(abs(x)-max(22,300-(y-800)*.37),y-1160,42,410)
   return [x,y,z+(c>0?collar+lapel+22*belly(x,y-1037,80,240):0),tx,shirt?max(y,732-.00155*x*x):ty]
 },100,10)
 // The waistband overlaps the thigh sockets even at the top of a stride.
 section(hips,[[-224,277,180],[-77,401,213],[64,394,226],[158,327,201],[183,165,122],[187,4,5]],pants)
 const limbs=[]
 for(const side of [-1,1]){
  const shoulder=group(spine,side*494,1554,-6),elbow=group(shoulder,0,-715),wrist=group(elbow,0,-618)
  section(shoulder,[[-83,8,12],[-51,79,103],[7,124,145],[119,132,150],[403,123,128],[614,112,121],[704,111,118],[781,61,64],[783,1,2]],cloth)
  section(elbow,[[-97,4,5],[-52,91,110],[41,117,123],[224,109,118],[492,93,103],[595,89,95],[597,3,3]],cloth)
  oval(elbow,ivory,0,-588,0,79,56,81)
  oval(wrist,skin,0,-94,0,55,115,86)
  for(let f=0;f<4;f++){
   const finger=group(wrist,0,-155,(f-1.5)*35)
   finger.rotation.z=-side*.16
   const size=[65,80,86,76][f]
   oval(finger,skin,0,-size*.65,0,18,size,19)
  }
  oval(wrist,skin,-side*31,-111,72,26,78,26).rotation.x=-.45
  for(let j=0;j<3;j++)oval(elbow,leather,side*89,-553+j*32,-29,10,13,13)
  const thigh=group(hips,side*200,0,0),knee=group(thigh,0,-1020),foot=group(knee,0,-1018)
  section(thigh,[[-129,6,6],[-50,163,179],[22,198,199],[278,188,185],[667,151,157],[992,136,145],[1081,110,106],[1100,12,12]],pants)
  section(knee,[[-123,12,13],[-48,121,132],[44,146,145],[297,151,163,-13],[640,130,128],[933,137,131],[1050,129,122],[1051,1,1]],pants)
  oval(foot,leather,0,-38,88,141,115,257)
  oval(foot,leather,0,-101,96,144,53,263)
  limbs.push({side,shoulder,elbow,wrist,thigh,knee,foot})
 }
 function pose({t=0,stride=0,walking=0,gesture=0,lookX=0,lookY=0,turn=0,tilt=0,nod=0,talk=0,show=1}){
  gaze.value.set(lookX,lookY)
  const phase=stride*PI*2
  const gait=sin(phase)*walking
  hips.position.y=2200-abs(gait)*56+sin(t*1.35)*3
  hips.rotation.y=.069*gait
  spine.rotation.set(-.014+.025*walking,-.08-.17*gait+.018*sin(t*.71),.012*sin(t*.88)+.027*gait)
  head.rotation.order='YXZ'
  head.rotation.set(.022+tilt+.016*sin(t*.94)+nod,.042+turn+.017*sin(t*.78),-.018+.015*cos(t*.82))
  for(const {side,shoulder,elbow,wrist,thigh,knee,foot} of limbs){
   const forward=side*gait,lift=max(0,cos(phase)*side)*walking
   thigh.rotation.x=-.382*forward-.24*lift
   knee.rotation.x=.031+.57*lift
   foot.rotation.x=-thigh.rotation.x-knee.rotation.x+.12*lift
   const open=max(0,side*gesture)*.85
   shoulder.rotation.set(.315*forward-.04-.22*open,side*.08,side*(.109+.025*sin(t*1.7)+.74*open))
   elbow.rotation.set(-.16-.14*walking-1.06*open,-side*.78*open,side*.64*open)
   wrist.rotation.set(-open*.24,side*(.18+open*.52),.16*open)
  }
  blink.value=pow(max(0,cos(t*1.47+1)),365)
  voice.value=talk*(.13+.87*abs(sin(t*13.7)*cos(t*3.9)))
  reveal.value=show
 }
 return {root,pose,cranium}
}
