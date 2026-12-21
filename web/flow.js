import * as T from './three.js'

// Shared with the opening torus. u and v keep each point on the same
// filament as the visitor moves forward and backward through the page.
export const pageUniforms=`
 uniform vec2 viewport,origin,attractor,heading;
 uniform float radiusPx,unwind,influence,sectionScale,along,foot;
 uniform vec4 weights;
 uniform vec3 labMix;
`

export const pageVertex=`
 // Ledger. The same number of points occupy each of three calibrated rings.
 float tier=floor(v*3.);
 float lane=fract(v*3.);
 float theta=tau*u+.32*time+sin(tier*2.)*.4;
 float jitter=pow(k,11.)*(q-.5);
 float rho=.67+lane*.47+.026*sin(5.*theta+tier+time)+jitter*.23;
 float lift=(tier-1.)*.46+.023*sin(theta*3.+time+tier);
 vec3 ledgerForm=vec3(rho*cos(theta),lift,rho*sin(theta));
 ledgerForm.yz*=rot(.33+.08*sin(t));
 ledgerForm.xy*=rot(-.13+.06*sin(t*.75));
 ledgerForm.x*=1.36;
 // A rotating open lattice for the alternative routes in Change Lab.
 float face=floor(u*6.),across=fract(u*6.)*2.-1.;
 vec3 cube=vec3(across,v*2.-1.,sign(mod(face,2.)-.5));
 if(face>3.5)cube=cube.zxy;
 else if(face>1.5)cube=cube.yzx;
 float grid=max(abs(across),abs(2.*v-1.));
 cube*=.69+.12*jitter;
 cube.xz*=rot(.7+time*.26);cube.yz*=rot(.51+sin(t)*.18);
 cube.xy*=rot(-.2);
 // Ordered feeds. Three sets of events braid, then separate again.
 float phi=u*7.9-1.3*time+tier*tau/3.;
 float bank=.24*lane+.46;
 vec3 braid=vec3((u-.5)*3.47,bank*sin(phi)+.045*sin(22.*u+t),bank*cos(phi));
 braid.y+=.54*jitter;
 braid.xy*=rot(.13);
 vec3 projectForm=ledgerForm*labMix.x+cube*labMix.y+braid*labMix.z;
 // The two paths of the incident intertwine in a single looping knot.
 float alpha=tau*u+.104*time;
 float beta=tau*v+time*.45;
 float tube=.132+.048*sin(6.*alpha+time)+.12*jitter;
 float rim=.74+.235*cos(alpha*3.+.44*time)+tube*cos(beta);
 vec3 knot=vec3(rim*cos(2.*alpha),rim*sin(2.*alpha),.45*sin(3.*alpha+.44*time)+tube*sin(beta));
 knot.xz*=rot(.38*sin(t));knot.yz*=rot(.55+.32*cos(t*.72));
 knot.xy*=rot(.28+.19*time);
 // Measured outputs. A spiral disk resolves into tightly spaced orbits.
 float shell=floor(v*4.);
 float seed=fract(v*4.);
 float dist=.16+.3*shell+.11*seed+.18*jitter;
 if(r>.81)dist=.06+1.16*pow(k,1.23);
 float angle=tau*u+time*.3/max(.38,dist)+.12*sin(t);
 dist+=.013*sin(angle*3.+time+shell)+.035*cos(angle*2.+shell);
 vec3 disk=vec3(dist*cos(angle),dist*sin(angle),.016*sin(u*35.+time)+jitter*.4);
 disk.yz*=rot(1.07+.13*sin(t));disk.xy*=rot(.16+.04*cos(t));
 disk.x*=1.36;
 vec3 form=a*weights.x+projectForm*weights.y+knot*weights.z+disk*weights.w;
 vec2 sculpt=origin+vec2(form.x,-form.y)*radiusPx;
 float fleck=pow(r,7.);
 float depth=clamp(.65+.36*form.z,.22,1.);
 float accent=labMix.x*(.52+.48*cos(lane*12.57))+labMix.y*(.19+.84*smoothstep(.80,1.,grid))+labMix.z*(.39+.6*pow(lane,3.));
 float glow=accent*weights.y+(.59+.36*cos(2.*beta+alpha))*weights.z+(.25+.7*pow(seed,4.)+.5*fleck)*weights.w;
 float band=.5+.41*form.y+.14*sin(theta*2.+time);
 band=mix(band,.97-.236*shell,weights.w);
 vec3 hue=mix(mix(vec3(.6,.31,1.),vec3(.26,.46,1.),smoothstep(-.03,.54,band)),vec3(.26,1.,.83),smoothstep(.44,.96,band));
 hue=mix(hue,vec3(.93,.96,1.),fleck*.83);
 // Stretch into a twisting river of light between two anchor positions.
 float s=u*1.16-.08+(k-.5)*.003;
 float pulse=along+time*.34;
 float phase=s*6.3+pulse;
 float twist=phase*1.5+v*3.7;
 float taper=sin(clamp(s,0.,1.)*3.14159);
 float curve=.49+.29*sin(phase*.78)+.08*cos(phase*1.54);
 float wisps=(v-.5)*(.065+.23*(.5+.5*cos(twist)));
 vec2 river=vec2(s,curve+wisps+.045*sin(twist)+.32*jitter);
 river.y=mix(river.y,.802-.055*s+.048*sin(phase)+wisps*.49+.095*jitter,foot);
 vec2 positionPx=mix(sculpt,river*viewport,unwind);
 // The signal spreads in transit, then gathers without collapsing to a dot.
 positionPx+=sin(unwind*3.14159)*vec2(sin(tau*v+time),cos(tau*r+time))*(.016+.082*fleck)*sectionScale;
 vec2 deltaPx=attractor-positionPx;
 float proximity=exp(-dot(deltaPx,deltaPx)/pow(min(viewport.x,viewport.y)*.225,2.))*influence*(1.-weights.x);
 positionPx+=proximity*(.24*deltaPx+.19*vec2(-deltaPx.y,deltaPx.x)+heading*14.);
 vec3 silk=mix(vec3(.55,.28,1.),vec3(.27,.55,1.),.5+.5*sin(phase));
 silk=mix(silk,vec3(.23,1.,.88),smoothstep(.12,1.,cos(phase*.75+v)));
 vec3 tint=mix(hue,silk,unwind);
 lightColor=mix(tint,lightColor,weights.x*(1.-unwind));
 lightColor=mix(lightColor,vec3(.85,1.,1.),.43*proximity);
 float small=clamp(radiusPx/111.,.74,1.);
 float strength=(.15+.98*glow)*(.2+.8*q)*(.47+.53*depth)*small;
 strength=mix(strength,shine,weights.x);
 float crest=pow(.5+.5*cos(17.*v+3.6*phase+time),9.);
 float silkGlow=(.115+.56*pow(k,3.)+.39*crest)*(.71+.29*taper);
 shine=mix(strength,silkGlow,unwind)*(1.+proximity*.94);
 size=mix(1.+1.05*k+2.7*pow(r,32.),size,weights.x);
 size=mix(size,1.+1.22*q+2.75*pow(r,26.),unwind);
 gl_Position=vec4(positionPx/viewport*vec2(2.,-2.)+vec2(-1.,1.),0.,1.);
 gl_PointSize=clamp(size*density,1.,7.);
`

// Long filaments and stray stars remain visible at the edges of the lab
// panels while the main formation moves between the open spaces.
function filaments(scene,U,compact){
 const n=compact?8100:17400
 const attr=new Float32Array(n*3)
 let rng=81
 const random=()=>((rng=rng*16807%2147483647)/2147483647)
 for(let i=0;i<n;i++)attr.set([i/n,random(),random()],i*3)
 const g=new T.BufferGeometry()
 g.setAttribute('position',new T.BufferAttribute(attr,3))
 const m=new T.ShaderMaterial({uniforms:U,transparent:true,depthWrite:false,blending:T.AdditiveBlending,
  vertexShader:`
   uniform float along,time,density,unwind,foot;
   uniform vec2 viewport;
   uniform vec4 weights;
   varying vec4 color;
   void main(){
    float u=position.x,r=position.y,k=position.z;
    float a=along*.8+time*.18;
    vec2 st;
    float size;
    if(u<.12){
     st=fract(vec2(k,r)+vec2(.014*sin(a+u*195.),along*.026*(.3+k)+.009*cos(u*17.+a)));
     size=.9+2.35*pow(fract(k*345.),8.);
     color=vec4(.67,.8,1.,(.1+.19*sin(u*132.+time*.84)+.17*k));
    }else{
     float p=(u-.12)/.88;
     float side=step(.5,p);
     float y=fract(p*2.)*1.14-.07;
     float phase=a+y*6.+.7*side;
     float wing=.075+.11*sin(phase*.73)+.064*cos(y*4.+a+side);
     float strand=(r-.5)*(.1+.15*sin(phase+r*2.));
     wing+=strand+.13*pow(k,7.);
     st=vec2(mix(wing,1.-wing,side),y);
     float brightness=.16+.62*pow(k,6.);
     color=vec4(mix(vec3(.49,.3,1.),vec3(.17,.92,.88),.5+.5*cos(phase+r*2.)),brightness*(1.07-.14*unwind));
     size=1.+.98*k+1.45*pow(r,19.);
    }
    color.a*=1.-weights.x;
    gl_Position=vec4(st*vec2(2.,-2.)+vec2(-1.,1.),0.,1.);
    gl_PointSize=clamp(density*size,1.,5.);
   }`,
  fragmentShader:`varying vec4 color;
   void main(){gl_FragColor=vec4(color.rgb,color.a*max(0.,1.-length(gl_PointCoord-.5)*2.));}`
 })
 const points=new T.Points(g,m);points.frustumCulled=false;scene.add(points)
}
const limit=n=>Math.max(0,Math.min(1,n))
const smooth=n=>limit(n)**2*(3-2*limit(n))
const mix=(a,b,t)=>a+(b-a)*t
const $=s=>document.querySelector(s)

export function createFlow(field,hero,signal){
 const gl=new T.WebGLRenderer({alpha:true,antialias:false,powerPreference:'low-power'})
 const canvas=gl.domElement,scene=new T.Scene(),camera=new T.OrthographicCamera(-1,1,1,-1,0,1)
 canvas.id='current';canvas.setAttribute('aria-hidden','true');canvas.inert=true
 document.body.append(canvas)
 const compact=innerWidth<760
 const U={...hero,density:{value:1}}
 for(const k of ['viewport','origin','attractor','heading'])U[k]={value:new T.Vector2()}
 for(const k of ['radiusPx','unwind','along','sectionScale','influence','foot'])U[k]={value:0}
 U.weights={value:new T.Vector4(1,0,0,0)}
 U.labMix={value:new T.Vector3(1,0,0)}
 field(scene,U,compact?23780:53360,0,true)
 filaments(scene,U,compact)
 const slots=Array.from(document.querySelectorAll('.orbit')),model=$('#model'),footer=$('footer')
 const cards=Array.from(document.querySelectorAll('.systems button'))
 const target=new T.Vector2(-900,-900),motion=new T.Vector2(),choice=new T.Vector3()
 let pointerTime=-5000,preview=-1,live=false,lost=false,dirty=true
 let w=0,h=0,ratio=0,heroDensity=1,stops=[],end=0,scrollTop=-1,previous=-1,drawY=-1
 const on=(node,name,fn)=>node.addEventListener(name,fn,{passive:true,signal})
 const invalidate=()=>{dirty=true}
 const sizeObserver=new ResizeObserver(invalidate)
 for(const el of [model,...slots,$('#projects'),$('.case'),$('#evidence'),footer])sizeObserver.observe(el)
 on(window,'resize',invalidate)
 on(window,'scroll',invalidate)
 on(window,'pointermove',e=>{
  if(!live||e.pointerType==='touch')return
  if(performance.now()-pointerTime>350)U.attractor.value.set(e.clientX,e.clientY)
  motion.set(e.movementX||0,e.movementY||0).clampLength(0,1)
  target.set(e.clientX,e.clientY);pointerTime=performance.now()
 })
 on(window,'pointerout',e=>{if(!e.relatedTarget)pointerTime=-5000})
 for(const [i,card] of cards.entries()){
  on(card,'pointerenter',e=>{if(e.pointerType!=='touch')preview=i})
  on(card,'pointerleave',()=>{preview=-1})
  on(card,'focus',()=>{if(card.matches(':focus-visible'))preview=i})
  on(card,'blur',()=>{preview=-1})
 }
 function enable(value){
  live=value&&!lost
  document.body.classList.toggle('currents',live)
  canvas.hidden=!live;dirty=true;pointerTime=-5000;drawY=-1
 }
 function dispose(){
  lost=true;enable(false);sizeObserver.disconnect();canvas.remove()
  scene.traverse(obj=>{obj.geometry?.dispose();obj.material?.dispose()});gl.dispose()
 }
 on(canvas,'webglcontextlost',dispose)
 signal.addEventListener('abort',dispose,{once:true})
 function layout(){
  dirty=false
  const width=canvas.clientWidth,height=canvas.clientHeight
  if(!width||!height)return
  const dpr=Math.min(devicePixelRatio,Math.max(1,Math.min(1.7,Math.sqrt(1900000/(width*height)))))
  if(w!==width||h!==height||ratio!==dpr){
   w=width;h=height;ratio=dpr
   gl.setPixelRatio(ratio);gl.setSize(w,h,false)
   U.viewport.value.set(w,h);U.sectionScale.value=Math.min(w,h)
  }
  const r=model.getBoundingClientRect(),mobile=r.width/r.height<1.14
  heroDensity=Math.max(.76,Math.min(1.32,Math.min(r.width,r.height)/740))
  const stages=slots.map((slot,i)=>{
   const b=slot.getBoundingClientRect()
   return {x:b.left+b.width*.5,y:b.top+b.height*.5,r:Math.min(b.width/(i===1?2.38:3.58),b.height/(i===1?2.32:1.94))}
  })
  const f=footer.getBoundingClientRect()
  scrollTop=Math.max(0,scrollY)
  stops=[{x:r.left+r.width*(mobile?.505:.534),y:r.top+r.height*(mobile?.477:.476),r:Math.min(r.height*.398,r.width*.464)},...stages]
  end=f.bottom-h
  if(drawY<0)drawY=scrollTop
 }
 // Ease only the particle path. Scrolling, focus and the document's
 // hit targets stay native, even for fast touch flicks and direction changes.
 function compose(dt){
  const lag=Math.min(170,h*.22)
  drawY=mix(Math.max(scrollTop-lag,Math.min(scrollTop+lag,drawY)),scrollTop,1-Math.exp(-dt*12.5))
  if(Math.abs(scrollTop-drawY)<.15)drawY=scrollTop
  const dy=scrollTop-drawY
  U.along.value=drawY/Math.max(w*.4,h*.74)
  let i=0,blend=0
  for(;i<3;i++){
   const gap=stops[i+1].y-stops[i].y
   const start=Math.min(gap*.34,h*.26)
   const finish=Math.min(start+gap*.68,h*(w<=760?.75:.625))
   const duration=Math.max(1,gap+start-finish)
   blend=smooth((start-(stops[i].y+dy))/duration)
   if(blend<1)break
  }
  if(i===3)blend=0
  const a=stops[i],b=stops[Math.min(i+1,3)]
  const weight=[0,0,0,0]
  weight[i]=1-blend
  if(i<3)weight[i+1]=blend
  U.weights.value.fromArray(weight)
  const footerMix=i===3?smooth((h*.2-a.y-dy)/Math.max(1,h*.2-a.y+Math.max(end,0))):0
  U.foot.value=footerMix
  U.unwind.value=Math.max(footerMix,Math.sin(Math.PI*blend)**1.35)
  U.radiusPx.value=mix(a.r,b.r,blend)
  U.origin.value.set(mix(a.x,b.x,blend),mix(a.y,b.y,blend)+dy*U.unwind.value)
  U.density.value=ratio*mix(w<760?.95:1.07,heroDensity,weight[0])
  canvas.style.setProperty('--cx',mix(U.origin.value.x,w*.55,footerMix)+'px')
  canvas.style.setProperty('--cy',mix(U.origin.value.y,h*.65,footerMix)+'px')
  canvas.style.setProperty('--strength',(.17-.09*U.unwind.value).toFixed(3))
  canvas.dataset.stage=footerMix>.96?'footer':blend>.01?'transition':['opening','projects','incident','results'][i]
 }
 function render(now,dt){
  if(!live)return
  const changed=dirty||scrollTop!==Math.max(0,scrollY)
  if(changed)layout()
  if(!w||!h)return
  if(changed||drawY!==scrollTop)compose(dt)
  const pick=preview<0?cards.findIndex(c=>c.getAttribute('aria-pressed')==='true'):preview
  choice.set(+(pick===0),+(pick===1),+(pick===2))
  if(previous!==pick){previous=pick;canvas.dataset.lab=String(pick)}
  const ease=1-Math.exp(-dt*7.5)
  U.labMix.value.lerp(choice,U.weights.value.y<.01?1:ease)
  U.influence.value+=((now-pointerTime<1300?1:0)-U.influence.value)*ease
  U.attractor.value.lerp(target,1-Math.exp(-dt*12))
  U.heading.value.lerp(motion,ease);motion.multiplyScalar(1-ease)
  gl.render(scene,camera)
 }
 return {enable,render,get live(){return live}}
}
