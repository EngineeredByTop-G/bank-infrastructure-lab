import {createFlow,pageUniforms,pageVertex} from './flow.js'
import * as T from './three.js'
import {person} from './person.js'

const clamp=(v,a=0,b=1)=>Math.max(a,Math.min(b,v))
const smooth=v=>{v=clamp(v);return v*v*(3-2*v)}
const TAU=Math.PI*2

// GPU choreography. One field takes the shape of a torus, a ledger,
// a routing lattice and a sequence of orbits, retaining each point's identity.
function field(scene,uniforms,n,mode,page=false){
 const coordinates=new Float32Array(n*3)
 let seed=91441+mode
 const rnd=()=>((seed=seed*16807%2147483647)/2147483647)
 for(let j=0;j<n;j++){
  const rows=mode===0?116:mode===1?64:80
  coordinates[j*3]=Math.floor(j/rows)/Math.ceil(n/rows)
  coordinates[j*3+1]=(j%rows)/rows
  coordinates[j*3+2]=rnd()
 }
 const g=new T.BufferGeometry()
 g.setAttribute('position',new T.BufferAttribute(coordinates,3))
 const m=new T.ShaderMaterial({uniforms,transparent:true,depthWrite:false,blending:T.AdditiveBlending,
 defines:{KIND:mode},vertexShader:`
   uniform float time,density,release,drift,azimuth,entrance,scroll;
   ${page?pageUniforms:''}
   uniform vec3 morph;
   uniform vec2 cursor;
   uniform float pull;
   varying vec3 lightColor;varying float shine;
   const float tau=6.2831853;
   mat2 rot(float r){float c=cos(r),s=sin(r);return mat2(c,s,-s,c);}
   void main(){
    float u=position.x,v=position.y,r=position.z;
    float k=fract(r*196.73), q=fract(r*41.3);
    float t=time*.42;
    vec3 a=vec3(0.);float col=0.,size=1.;
    #if KIND==0
     float x=tau*u+.118*t;
     float y=tau*v+.65*t+2.*x;
     float amp=.218+.083*sin(3.*x-t)+.036*sin(7.*x+1.5*t);
     float ring=.805+cos(y)*amp+.08*sin(3.*x+t)+.025*sin(12.*x+y+t);
     float fine=(r-.5)*.009+pow(k,17.)*.19*sin(r*442.);
     ring+=fine;
     a=vec3(ring*cos(x),ring*sin(x),amp*sin(y)+.15*cos(4.*x+t)+fine);
     a.xz*=rot(.22+azimuth*.64+.11*cos(t));
     a.yz*=rot(.26+.11*sin(t)+drift*.15+scroll*.94);
     a.xy*=rot(-.19+t*.11);
     col=.5+.45*a.y-.23*a.x+.095*sin(x*4.+t);
     size=.95+1.1*k+pow(q,26.)*2.6;
     shine=(.23+.46*r)*(.69+.29*sin(y*2.+x+t))+.07;
     // Three project silhouettes
     vec3 ledger=vec3(cos(x)*(.74+.11*q),(.5-v)*1.22, sin(x)*(.74+.11*q));
     ledger.y+=.09*(floor(v*3.)-1.)*-1.;
     ledger.yz*=rot(.38);
     vec3 network=vec3(cos(x),sin(x),cos(y))*.76;
     network.xy/=max(abs(cos(x)),abs(sin(x)));
     network.yz*=rot(.44);network.xz*=rot(.52+t*.4);
     float radius=.42+floor(v*4.)*.2+q*.039;
     vec3 track=vec3(radius*cos(x),radius*sin(x),.04*k);
     track.yz*=rot(.9+floor(v*4.)*.19+.08*sin(x*3.+t));
     track.xy*=rot(.3);
     float w=morph.x+morph.y+morph.z;
     a=a*(1.-w)+ledger*morph.x+network*morph.y+track*morph.z;
     a.z-=1.24;
     shine*=.98-.33*w;
    #elif KIND==1
     // A twisted stream crosses the suit and disperses into single points.
     float x=(u-.5)*3.9;
     float f=x*3.5-t*.4+v*1.1;
     float s=.11+.15*(1.+sin(x*3.+time*.29));
     float stream=-.64+.106*sin(f)+.21*x+.12*cos(2.4*x+t*.46);
     float stray=pow(r,6.)*sin(q*785.)*.24;
     a=vec3(x,stream+s*(v-.5)+stray, .41+v*.55+.1*cos(f));
     a.y+=drift*x*.04-scroll*.27;
     size=.68+1.35*k+pow(r,31.)*2.8;
     col=.51+.39*sin(x*1.97+v+t*.26);
     shine=(.08+.51*pow(k,3.))*(.6+.4*sin(u*9.+v+t))*(1.-smoothstep(1.1,1.94,abs(x)))*(1.-release);
    #else
     float x=(r-.5)*5.1;float y=(k-.5)*3.1;
     a=vec3(x+.09*sin(t+y*6.),y+.09*sin(t*.56+x),q*1.4-1.47);
     size=.8+2.*pow(q,4.)+pow(q,55.)*3.;
     col=k;shine=(.26+.22*sin(x*97.+t*2.))*(.23+.76*q);
    #endif
    vec3 ice=vec3(.32,1.,.86),lilac=vec3(.63,.38,1.),indigo=vec3(.21,.42,1.);
    lightColor=mix(mix(lilac,indigo,smoothstep(.05,.53,col)),ice,smoothstep(.47,1.,col));
    lightColor=mix(lightColor,vec3(.96,.98,1.),pow(r,6.)*.74);
    float cloud=1.-entrance;
    a.xy*=rot(cloud*(1.2+r*.72));
    a*=1.+cloud*(1.+k);
    // A moving attraction with a rotating wake. Each filament bends by a
    // different amount, while the original particle coordinates stay intact.
    vec2 delta=cursor-a.xy;
    float d=length(delta);
    float wave=exp(-1.52*d*d)*pull;
    vec2 tangent=vec2(-delta.y,delta.x);
    a.xy+=wave*(delta*(.56+.16*sin(t*3.+v*6.28))+tangent*.46);
    a.z+=wave*.15;
    lightColor=mix(lightColor,vec3(.67,.97,1.),wave*.62);
    shine*=1.+wave*1.4;
    gl_Position=projectionMatrix*modelViewMatrix*vec4(a,1.);
    gl_PointSize=clamp(size*density,1.,8.);
    ${page?pageVertex:''}
   }`,
   fragmentShader:`
    varying vec3 lightColor; varying float shine;
    void main(){float f=1.-length(gl_PointCoord-.5)*2.;
     if(f<0.)discard;
     gl_FragColor=vec4(lightColor,shine*pow(f,.83));
    }`})
 const cloud=new T.Points(g,m);cloud.frustumCulled=false;scene.add(cloud);return cloud
}

function birth(scene,model,uniforms){
 // Sample the actual 3D surfaces for the opening particle assembly.
 model.updateMatrixWorld(true)
 const samples=[]
 model.traverse(obj=>{
  if(!obj.isMesh)return
  const pos=obj.geometry.attributes.position,p=new T.Vector3()
  for(let i=0;i<pos.count;i+=2){
   p.fromBufferAttribute(pos,i).applyMatrix4(obj.matrixWorld)
   if(p.y>2890&&p.z>0)samples.push(p.x,p.y,p.z)
  }
 })
 const g=new T.BufferGeometry();g.setAttribute('position',new T.Float32BufferAttribute(samples,3))
 const m=new T.ShaderMaterial({uniforms,transparent:true,depthWrite:false,blending:T.AdditiveBlending,
  vertexShader:`
  uniform float entrance,density;
  varying float r;
  void main(){
   r=fract(sin(dot(position.xy,vec2(.235,.142)))*24434.);
   vec3 p=position;
   float d=1.-smoothstep(0.,.9,entrance);
   p+=vec3(sin(r*67.)*1200.,cos(r*83.)*900.,400.)*d;
   p.z+=25.;gl_Position=projectionMatrix*modelViewMatrix*vec4(p,1.);
   gl_PointSize=density*(.62+2.1*r);
  }`,
  fragmentShader:`
   uniform float entrance;varying float r;
   void main(){gl_FragColor=vec4(.34+r*.38,.83,1.,(1.-smoothstep(.58,1.,entrance))*(1.-length(gl_PointCoord-.5)*2.));}
  `})
 const points=new T.Points(g,m);points.frustumCulled=false;scene.add(points);return points
}
export async function drawLab(select){
 const el=document.querySelector('#scene'), stage=document.querySelector('#stage')
 const renderer=new T.WebGLRenderer({antialias:true,alpha:true,powerPreference:'low-power'})
 const canvas=renderer.domElement
 canvas.setAttribute('aria-hidden','true')
 const scene=new T.Scene(),cam=new T.OrthographicCamera(-1,1,1,-1,1,30000)
 cam.position.set(0,0,7500)
 scene.add(new T.HemisphereLight(0xc0d7ff,0x9193b7,1.46))
 for(const [color,strength,x,y,z] of [[0xefebff,1.49,-2,3,4],[0x847bff,3.2,2,1,-2],[0x69ecd6,1.52,-2,2,-3]]){
  const light=new T.DirectionalLight(color,strength);light.position.set(x,y,z);scene.add(light)
 }
 const U={}
 for(const k of ['time','entrance','release','azimuth','density','drift','scroll'])U[k]={value:0}
 U.morph={value:new T.Vector3()}
 const isSmall=innerWidth<750
 const clouds=[field(scene,U,isSmall?28072:63800,0),field(scene,U,isSmall?13248:30976,1),field(scene,U,isSmall?1760:3800,2)]
 const guide=await person(scene)
 guide.pose({})
 const assembling=birth(scene,guide.root,U)
 U.cursor={value:new T.Vector2()}
 U.pull={value:0}
 el.append(canvas)
 const motion=document.querySelector('#motion'),home=document.querySelector('#home')
 const pref=matchMedia('(prefers-reduced-motion: reduce)'),reduce=pref.matches
 const life=new AbortController(),signal=life.signal
 let flow=null
 const aim=new T.Vector2()
 let active=false,lastMove=0,vertical=0
 let moving=!reduce,visible=true,dirty=true,raf=0,last=0,t=0,entry=reduce?2:0
 let yaw=0,pitch=0,hover=0,pointer=0,pointerY=0,drag=null,progress=0
 let tour=null,travel=0,response=2,previous=-1,direction=1
 const shape=new T.Vector3()
 function project(i){shape.set(+(i===1),+(i===2),+(i===3));if(!moving)U.morph.value.copy(shape);request()}
 document.querySelectorAll('.pin').forEach((p,i)=>{
   p.onmouseenter=p.onfocus=()=>{if(!tour)project(i+1)}
   p.onmouseleave=p.onblur=()=>{if(!tour)project(0)}
 })
 function rest(){
  active=false;pointer=pointerY=0
 }
 function button(){
  if(!flow&&moving){
   try{flow=createFlow(field,U,signal)}catch{document.querySelector('#current')?.remove()}
  }
  flow?.enable(moving)
  document.body.classList.toggle('interactive',moving)
  document.body.classList.toggle('paused',!moving)
  motion.innerHTML=window.icon(moving?'pause':'play')
  motion.title=moving?'Pause motion':'Resume motion';motion.setAttribute('aria-label',motion.title)
 }
 function setMotion(on){
  moving=on;entry=2;rest()
  hover=vertical=U.pull.value=0
  if(!moving){travel=4;response=2;progress=0}
  button();request()
 }
 pref.addEventListener('change',()=>setMotion(!pref.matches),{signal})
 motion.onclick=()=>setMotion(!moving);button()
 home.onclick=()=>{rest();yaw=pitch=hover=vertical=U.pull.value=0;project(0)}
 // Sample across the whole hero, including its typography and controls.
 // Only gaze and the field respond. The camera stays locked to its slot.
 function aimAt(x,y){
  if(!moving||drag||(!visible&&!tour))return
  const r=(tour?stage:el).getBoundingClientRect()
  if(!r.width||!r.height)return
  const u=(x-r.left)/r.width,v=(y-r.top)/r.height
  aim.set(u,v)
  pointer=clamp((u-.52)*1.46,-1,1)
  pointerY=clamp((v-.37)*1.64,-1,1)
  lastMove=performance.now();active=true
 }
 window.addEventListener('pointermove',e=>{
  if(!moving||e.pointerType==='touch')return
  const item=e.target.closest('[data-lab]')
  if(item){
   const r=item.getBoundingClientRect()
   item.style.setProperty('--lx',(e.clientX-r.left)+'px')
   item.style.setProperty('--ly',(e.clientY-r.top)+'px')
  }
  if(tour||e.target.closest('#hero,header'))aimAt(e.clientX,e.clientY)
  else rest()
 },{signal,passive:true})
 window.addEventListener('focusin',e=>{
  if(!moving||!e.target.matches(':focus-visible'))return
  if(!tour&&!e.target.closest('#hero,header'))return rest()
  const r=e.target.getBoundingClientRect()
  aimAt(r.left+r.width*.5,r.top+r.height*.5)
 },{signal})
 window.addEventListener('pointerout',e=>{if(!e.relatedTarget)rest()},{signal})
 window.addEventListener('blur',rest,{signal})
 canvas.onpointerdown=e=>{if(tour||!e.isPrimary||e.button!==0)return;rest();drag=[e.clientX,e.clientY,yaw,pitch];canvas.setPointerCapture(e.pointerId)}
 canvas.onpointermove=e=>{
   if(tour)return
   if(!drag)return
   yaw=drag[2]+(e.clientX-drag[0])*.009;pitch=clamp(drag[3]+(e.clientY-drag[1])*.002,-.11,.13);request()
 }
 canvas.onlostpointercapture=canvas.onpointercancel=()=>{drag=null}
 canvas.onpointerup=e=>{if(drag&&Math.hypot(drag[0]-e.clientX,drag[1]-e.clientY)<5)select(3);drag=null}
 function request(){dirty=true;if(!raf)raf=requestAnimationFrame(paint)}
 function resize(){
   const owner=tour?stage:el
   const w=owner.clientWidth,h=owner.clientHeight
   if(!w||!h)return
   renderer.setPixelRatio(Math.min(devicePixelRatio,innerWidth<760?1.7:1.55))
   renderer.setSize(w,h,false);request()
 }
 const observer=new ResizeObserver(resize);observer.observe(el);observer.observe(stage)
 const visibility=new IntersectionObserver(entries=>{
  visible=entries[0].isIntersecting
  if(visible)request()
  else if(!tour){rest();hover=vertical=U.pull.value=0}
 })
 visibility.observe(el)
 window.addEventListener('scroll',()=>{
  if(!tour&&moving){
   rest();progress=clamp(scrollY/el.clientHeight)
   if(visible)request()
  }
 },{signal,passive:true})
 function paint(now){
   raf=0
   if(!tour&&!visible&&!flow?.live)return
   if(moving)raf=requestAnimationFrame(paint)
   if(!dirty&&now-last<(active||drag||flow?.live?15:30))return
   const dt=last?clamp((now-last)/1000,0,.29):.016;last=now;dirty=false
   if(moving){t+=dt;entry+=dt;travel+=dt;response+=dt}
   const w=canvas.clientWidth,h=canvas.clientHeight
   if(!h||!w)return
   const entering=smooth(entry/1.25)
   U.time.value=t;U.entrance.value=entering;U.release.value=tour?1:0
   U.density.value=renderer.getPixelRatio()*clamp(Math.min(w,h)/740,.76,1.32)
   U.morph.value.lerp(shape,1-Math.exp(-dt*4.2))
   if(now-lastMove>2100)rest()
   const ease=1-Math.exp(-dt*(active?8.4:3.6))
   hover+=(pointer-hover)*ease;vertical+=(pointerY-vertical)*ease
   U.pull.value+=((active?.74:0)-U.pull.value)*ease
   const mobile=w/h<1.14
   U.scroll.value=tour?0:progress
   U.azimuth.value=(tour?0:yaw)+hover*.27
   U.drift.value=vertical*.63
   if(!tour)flow?.render(now,dt)
   clouds[0].visible=!!tour||!flow?.live
   if(!tour&&!visible)return
   const walking=tour?1-smooth((travel-1.14)/.65):0
   const zoom=tour?smooth((travel-1.44)/1.5):0
   const height=tour?5200-zoom*Math.min(2660,Math.max(0,5030-1600*h/w)):Math.max(mobile?1770:1950,1490*h/w)
   const width=height*w/h,center=tour?2350+(5200-height)*.54:4700-height*(mobile?.135:.181)
   cam.left=-width*.5;cam.right=width*.5;cam.top=center+height*.5;cam.bottom=center-height*.5
   if(!tour){cam.top=center+height*(mobile?.245:.353);cam.bottom=cam.top-height}
   cam.updateProjectionMatrix()
   const rad=tour?Math.min(width*.49,height*.42):Math.min(height*.398,width*.464)
   const px=tour?0:width*(mobile?.005:.034)
   const offsetX=px+hover*.021*width,offsetY=height*((tour?.49:mobile?.477:.476)+vertical*.02)
   const cursor=U.cursor.value
   const mx=((aim.x-.5)*width-offsetX)/rad,my=(offsetY-aim.y*height)/rad
   cursor.x+=(mx-cursor.x)*ease;cursor.y+=(my-cursor.y)*ease
   for(const c of clouds){c.scale.setScalar(rad);c.position.set(offsetX,cam.top-offsetY,0)}
   const slide=1-smooth(travel/1.68)
   guide.root.position.x=tour?(-direction*slide*Math.min(width*.44,1280) - .075*width):px
   guide.root.rotation.y=tour?(.08+direction*walking*.93+hover*.055):(-.12+.29*Math.tanh(yaw)+hover*.072)
   guide.root.position.y=0
   guide.pose({
    t,stride:travel*1.08,walking,
    lookX:hover*.84,lookY:vertical*.78,
    turn:tour?.05+Math.sin(t*.63)*.069+hover*.071:(-.015+hover*.134+.107*Math.tanh(yaw)),
    tilt:(tour?.033:pitch)+vertical*.077,
    gesture:tour?(1-walking)*(.68+.22*Math.sin(t*1.4)):0,
    talk:tour?.speaking?1:0,
    show:tour?1:smooth((entering-.31)/.5),
    nod:tour&&response<1?Math.sin(response*6.28)*.115:0
   })
   if(tour&&response<1&&tour.correct===false)guide.root.rotation.y+=Math.sin(response*12.56)*.149
   guide.root.visible=!!tour||entering>.31
   assembling.visible=!tour&&entering<1
   clouds[1].visible=!tour
   if(canvas.dataset.look!==hover.toFixed(2))canvas.dataset.look=hover.toFixed(2)
   canvas.dataset.rotation=yaw.toFixed(3);canvas.dataset.pose=tour?(walking>.08?'walk':'present'):'portrait'
   if(entering>=1)canvas.dataset.ready='yes'
   renderer.render(scene,cam)
   if(canvas.style.opacity)canvas.style.removeProperty("opacity")
 }
 function update(next){
   rest();hover=vertical=U.pull.value=0
   tour=next
   if(tour){
    if(canvas.parentElement!==stage){canvas.style.opacity='0';stage.append(canvas)}
    if(tour.step!==previous){
     const chapter=i=>i<0?-1:i<2?0:i<5?1:2
     if(chapter(previous)!==chapter(tour.step))travel=moving?0:4
     direction=previous<tour.step?1:-1;previous=tour.step
     project([1,1,2,2,2,3,3,0][tour.step])
    }
    if(tour.feedback&&moving)response=0
   }else{
    if(canvas.parentElement!==el){canvas.style.opacity='0';el.append(canvas)}
    previous=-1;project(0);entry=2
   }
   resize();request()
 }
 resize();request()
 canvas.addEventListener('webglcontextlost',()=>{
  life.abort();visibility.disconnect();observer.disconnect();cancelAnimationFrame(raf)
  document.body.classList.remove('interactive','paused')
  window.dispatchEvent(new Event('labfallback'))
 })
 return {update}
}
