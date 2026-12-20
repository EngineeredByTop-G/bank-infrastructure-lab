import * as T from './three.js'

export function drawLab(select) {
 const el=document.querySelector('#scene'), pins=[...document.querySelectorAll('.pin')]
 const renderer=new T.WebGLRenderer({antialias:true,alpha:true,powerPreference:'low-power'})
 const canvas=renderer.domElement
 el.append(canvas)
 const scene=new T.Scene(), rig=new T.Group(), cam=new T.OrthographicCamera(-6,6,5,-5,.1,90)
 scene.add(rig)
 const v=(...xyz)=>new T.Vector3(...xyz), blue=0x549dff, ice=0x98fff5, cyan=0x28fadd,amber=0xffac47
 const add=(parent,node,x=0,y=0,z=0)=>{parent.add(node);node.position.set(x,y,z);return node}
 const group=(p,...xyz)=>add(p,new T.Group(),...xyz)
 const light=(color,i,...xyz)=>add(scene,new T.DirectionalLight(color,i),...xyz)
 light(0xaed5ff,2.7,-4,9,5); light(0x3979f5,3,5,3,-5);light(0x42ffda,1.1,-4,0,-3)
 scene.add(new T.HemisphereLight(0xceeaff,0x052636,1.4))
 const solid=color=>new T.MeshStandardMaterial({color,metalness:.58,roughness:.39})
 const glass=(color,opacity)=>new T.MeshBasicMaterial({color,transparent:true,opacity,depthWrite:false})
 const steel=solid(0x38516b), slate=solid(0x16273e), edge=solid(0x7599bd), black=solid(0x061020)
 const lit=color=>new T.MeshBasicMaterial({color})
 const neon=lit(cyan),laser=lit(blue),white=lit(ice),gold=lit(amber)
 const cube=new T.BoxGeometry(1,1,1), cyl=new T.CylinderGeometry(1,1,1,72)
 const batches=new Map()
 function shape(p,g,m,x,y,z,w,h,d,rot=0){
   const mesh=new T.Mesh(g,m);mesh.scale.set(w,h,d);mesh.rotation.y=rot;add(p,mesh,x,y,z)
   if(!m.transparent){const k=m.id+':'+g.id;if(!batches.has(k))batches.set(k,[]);batches.get(k).push(mesh)}
   return mesh
 }
 const box=(p,m,...a)=>shape(p,cube,m,...a)
 const disk=(p,m,y,r,h)=>shape(p,cyl,m,0,y,0,r,h,r)
 function wire(p,color,points,opacity=1){
   return add(p,new T.Line(new T.BufferGeometry().setFromPoints(points.map(a=>v(...a))),new T.LineBasicMaterial({color,transparent:true,opacity})))
 }
 function rim(p,color,y,r,opacity=1){
   const e=.21
   wire(p,color,[[-r+e,y,-r],[r-e,y,-r],[r,y,-r+e],[r,y,r-e],[r-e,y,r],[-r+e,y,r],[-r,y,r-e],[-r,y,-r+e],[-r+e,y,-r]],opacity)
 }
 function ring(p,color,y,r,alpha=1){
   wire(p,color,Array.from({length:101},(_,i)=>[r*Math.cos(i*Math.PI/50),y,r*Math.sin(i*Math.PI/50)]),alpha)
 }
 const tex=document.createElement('canvas');tex.width=tex.height=128
 let ctx=tex.getContext('2d'),g=ctx.createRadialGradient(64,64,0,64,64,64)
 ;[[0,1],[.12,.58],[.34,.2],[.64,.054],[1,0]].forEach(([o,a])=>g.addColorStop(o,'rgba(255,255,255,'+a+')'))
 ctx.fillStyle=g;ctx.fillRect(0,0,128,128)
 const spot=new T.CanvasTexture(tex)
 function halo(p,x,y,z,color,w,h,opacity=.48){
   const s=add(p,new T.Sprite(new T.SpriteMaterial({map:spot,color,opacity,transparent:true,depthWrite:false,blending:T.AdditiveBlending})),x,y,z);s.scale.set(w,h,1);return s
 }
 let seed=23
 const rand=()=>((seed=seed*16807%2147483647)/2147483647)
 const anchors=[], targets=[]
 function station(x,z,idx,h){
  const p=group(rig,x,0,z);p.rotation.y=.68
  anchors.push(add(p,new T.Object3D(),0,h,0))
  const target=box(p,glass(0,0),0,h/2,0,2.75,h,2.75);target.userData.id=idx;targets.push(target)
  const color=idx===1?blue:cyan, led=idx===1?laser:neon
  for(let i=0;i<3;i++){
   const y=i*.15
   box(p,i===1?steel:slate,0,y,0,2.79-i*.08,.13,2.79-i*.08)
   rim(p,i===1?color:0x5086a9,y+.071,1.395-i*.04,.84)
  }
  rim(p,color,.38,1.18)
  for(let i=0;i<4;i++){
    const side=group(p);side.rotation.y=i*Math.PI/2
    box(side,led,0,.166,1.36,1.91,.034,.02)
    for(let j=0;j<12;j++)box(side,edge,(j-5.5)*.16,.391,1.236,.042,.016,.13)
    for(let s of [-1,1])box(side,edge,1.23*s,.395,1.23,.095,.03,.095)
    halo(side,0,.18,1.39,color,2,.35,.45)
  }
  halo(p,0,.41,0,color,5,3,.28)
  return p
 }
 const db=station(-3.64,.83,0,3.05),net=station(0,-2.85,1,2.78),feed=station(3.64,.83,2,3.05)
 // Register · a stack of ledger platters with read heads
 for(let i=0;i<4;i++){
  let y=.55+i*.59
  disk(db,black,y,1.065,.24);disk(db,neon,y+.12,1.02,.05)
  disk(db,steel,y+.19,1.08,.09);disk(db,slate,y+.31,1.09,.17)
  disk(db,edge,y+.395,1.09,.026)
  ring(db,ice,y+.41,1.068,.92)
  for(let j=0;j<64;j++){
   const t=j*Math.PI/32
   box(db,j%8===0?white:j%4===0?laser:steel,1.092*Math.sin(t),y+.32,1.092*Math.cos(t),.026,.101,.019,t)
  }
  halo(db,-.06,y+.13,1.09,cyan,2.7,.5,.52)
 }
 for(let i=0;i<7;i++)ring(db,i%2?0x5289a4:cyan,2.744,.37+i*.098,i%2?.6:.94)
 disk(db,black,2.749,.36,.028);disk(db,neon,2.773,.22,.024)
 halo(db,0,2.82,0,cyan,2.3,.91,.79)
 // Redundant routing chassis
 for(let i=0;i<3;i++){
  const y=.71+i*.64
  box(net,black,0,y,0,2.22,.53,2.22);box(net,steel,0,y+.218,0,2.34,.122,2.34)
  box(net,slate,0,y+.29,0,2.28,.033,2.28);rim(net,blue,y+.31,1.08)
  for(let j=0;j<4;j++){
   const side=group(net);side.rotation.y=j*Math.PI/2
   box(side,laser,0,y-.194,1.12,2.16,.043,.04)
   for(let a=0;a<10;a++){
    let x=-.95+.21*a
    box(side,steel,x,y+.048,1.12,.17,.148,.06);box(side,black,x,y+.048,1.154,.133,.097,.02)
    box(side,rand()>.45?white:laser,x,y-.079,1.145,.068,.026,.036)
   }
   halo(side,0,y-.2,1.15,blue,2.4,.52,.65)
  }
 }
 for(let i=0;i<4;i++){let side=group(net);side.rotation.y=i*Math.PI/2
  box(side,edge,.59,2.35,.59,.44,.108,.44);box(side,laser,.59,2.412,.59,.35,.02,.35)
  wire(side,ice,[[.59,2.43,.59],[0,2.43,0],[-.59,2.43,.59]],.9)
 }
 box(net,white,0,2.425,0,.29,.046,.29);halo(net,0,2.5,0,blue,3,1.4,.68)
 // Feed receiver · translucent memory banks and luminous release bars
 for(let i=0;i<6;i++){
  let x=(i-2.5)*.36,h=[1.08,1.54,2.02,2.38,1.86,1.32][i],y=.56+h
  box(feed,black,x,.49,0,.31,.18,2.12)
  box(feed,glass(i%2?0x157c99:0x37fbd8,.21),x,.56+h/2,0,.25,h,1.87)
  for(const s of [-1,1]){
   box(feed,neon,x+s*.12,y,0,.015,.02,1.9)
   box(feed,neon,x+s*.12,.56+h/2,.94,.016,h,.015)
  }
  for(let j=0;j<h/.105;j++){
   box(feed,rand()>.55?neon:steel,x,.585+j*.102,.957,.155,.046,.017)
  }
  for(let j=0;j<8;j++){
    const high=rand()*(h-.22)
    box(feed,j%3?laser:neon,x,.56+high/2,.73-j*.21,.036,high,.024)
    box(feed,white,x,.56+high,.73-j*.21,.05,.06,.06)
  }
  box(feed,white,x,y,0,.1,.036,1.91);halo(feed,x,y,0,cyan,.79,1.2,.5)
 }
 const hub=group(rig,0,0,2.48)
 for(let i=0;i<3;i++){disk(hub,i===1?steel:black,.07+i*.1,.96-i*.08,.092);ring(hub,amber,.126+i*.1,.96-i*.08,.85)}
 ring(hub,amber,.329,.52);ring(hub,amber,.03,1.15,.45)
 const missing=group(hub,0,1.3,0)
 const core=box(missing,glass(0xff7e25,.145),0,0,0,.96,.96,.96)
 core.userData.id=3;targets.unshift(core)
 missing.rotation.y=.68
 add(missing,new T.LineSegments(new T.EdgesGeometry(core.geometry),new T.LineBasicMaterial({color:0xffc675})))
 for(let i=0;i<4;i++){
   const side=group(missing);side.rotation.y=i*Math.PI/2
   for(let s of [-1,1]){
    const m=glass(amber,.98)
    box(side,m,s*.5,.425,.5,.034,.17,.034)
    box(side,m,s*.425,.5,.5,.17,.034,.034)
    box(side,m,s*.425,-.5,.5,.17,.034,.034)
   }
 }
 const tag=document.createElement('canvas');tag.width=tag.height=192
 const tc=tag.getContext('2d');tc.textAlign='center';tc.fillStyle='#ffe5ae';tc.font='bold 98px monospace';tc.fillText('19',96,130)
 const number=new T.Sprite(new T.SpriteMaterial({map:new T.CanvasTexture(tag),transparent:true,depthWrite:false,depthTest:false}));number.scale.setScalar(.82);add(hub,number,0,1.3,.01);number.renderOrder=10
 halo(hub,0,.36,0,amber,3.1,1.25,.85);halo(hub,0,1.36,0,0xff7926,3.42,3.42,.56)
 const movers=[]
 function route(points,color,n=3){
  const path=new T.CurvePath()
  for(let i=1;i<points.length;i++)path.add(new T.LineCurve3(v(...points[i-1]),v(...points[i])))
  wire(rig,color,points,.85)
  for(let i=0;i<n;i++){const s=halo(rig,0,0,0,color,.55,.55,.95);add(s,new T.Mesh(new T.SphereGeometry(.033,6,4),lit(0xffffff)));movers.push({path,s,offset:rand(),speed:.077+rand()*.12})}
 }
 for(const side of [-1,1]){
  for(let i=-1;i<2;i++){
   let x=side*(3.64+i*.16)
   route([[x,.099,.83],[x,.099,-1.74],[side*(2.53+i*.32),.099,-2.85-i*.16],[0,.099,-2.85-i*.16]],i?0x329ab8:cyan)
   route([[x,.09,.83],[x,.09,1.34],[side*(2.5+i*.32),.09,2.48-i*.16],[0,.09,2.48-i*.16]],i?0x329ab8:cyan)
  }
  route([[side*.1,.05,-2.8],[side*.1,.05,.92],[side*.4,.05,1.22],[side*.4,.05,2.4]],blue,4)
 }
 // fine circuit board paths
 for(let i=0;i<82;i++){
  const side=rand()>.5?1:-1, x=side*(rand()*5+.3),z=rand()*10-5.6, d=rand()*1.8+.5
  const color=rand()>.5?0x2d809e:0x4474a0
  wire(rig,color,[[x,-.08,z],[x+d*side,-.08,z],[x+(d+.7)*side,-.08,z-.7],[x+(d+2)*side,-.08,z-.7]],.32)
  box(rig,rand()>.55?steel:laser,x,-.07,z,.042,.016,.042)
 }
 const grid=new T.GridHelper(28,42,0x1e4561,0x16334e);grid.material.transparent=true;grid.material.opacity=.45;grid.position.y=-.11;grid.rotation.y=.68;rig.add(grid)
 const stars=[]
 for(let i=0;i<430;i++)stars.push(rand()*14-7,rand()*5,rand()*12-7)
 const pts=new T.BufferGeometry();pts.setAttribute('position',new T.Float32BufferAttribute(stars,3))
 add(rig,new T.Points(pts,new T.PointsMaterial({size:.026,color:0x63baf7,transparent:true,opacity:.63})))
 // Batch the fixed parts so the model stays light on mobile GPUs.
 rig.updateMatrixWorld()
 for(const parts of batches.values()){
   const mesh=new T.InstancedMesh(parts[0].geometry,parts[0].material,parts.length)
   parts.forEach((part,i)=>{mesh.setMatrixAt(i,part.matrixWorld);part.removeFromParent()});rig.add(mesh)
 }
 let yaw=0,pitch=.51,start,t=0,last=0,frame=0,visible=true,dirty=true
 const motion=document.querySelector('#motion'),home=document.querySelector('#home')
 let moving=!matchMedia('(prefers-reduced-motion: reduce)').matches
 function sync(){
   motion.innerHTML=window.icon(moving?'pause':'play')
   motion.title=moving?'Pause motion':'Resume motion';motion.setAttribute('aria-label',motion.title)
 }
 motion.onclick=()=>{moving=!moving;sync();request()};sync()
 home.onclick=()=>{yaw=0;pitch=.51;request()}
 const ray=new T.Raycaster()
 function pick(e){
  const r=canvas.getBoundingClientRect()
  ray.setFromCamera({x:(e.clientX-r.left)*2/r.width-1,y:1-(e.clientY-r.top)*2/r.height},cam)
  return ray.intersectObjects(targets,false)[0]?.object.userData.id
 }
 canvas.onpointerdown=e=>{start=[e.clientX,e.clientY,yaw,pitch];canvas.setPointerCapture(e.pointerId)}
 canvas.onpointermove=e=>{
  if(!start){canvas.style.cursor=pick(e)!=null?'pointer':'grab';return}
  yaw=start[2] + (e.clientX-start[0])*.007;pitch=T.MathUtils.clamp(start[3]+(e.clientY-start[1])*.004,.34,.91);request()
 }
 canvas.onpointercancel=()=>{start=null}
 canvas.onpointerup=e=>{
  if(start&&Math.hypot(start[0]-e.clientX,start[1]-e.clientY)<6){let i=pick(e);if(i!=null)select(i)}
  start=null
 }
 let w,h
 new ResizeObserver(()=>{
  w=el.clientWidth;h=el.clientHeight
  if(!w||!h)return
  renderer.setPixelRatio(Math.min(devicePixelRatio,1.8));renderer.setSize(w,h,false)
  const width=Math.max(13.1,8.6*w/h)
  cam.left=-width/2;cam.right=width/2;cam.top=width*h/w/2;cam.bottom=-cam.top;cam.updateProjectionMatrix();request()
 }).observe(el)
 new IntersectionObserver(es=>{visible=es[0].isIntersecting;if(visible)request()}).observe(el)
 function request(){dirty=true;if(!frame)frame=requestAnimationFrame(paint)}
 function paint(now){
  frame=0;if(!visible||!w||!h)return
  if(moving)frame=requestAnimationFrame(paint)
  if(!dirty&&now-last<32)return
  dirty=false
  if(moving)t+=Math.min((now-last)*.001,.06)
  last=now;rig.rotation.y=yaw
  cam.position.set(0,1+20*Math.sin(pitch),20*Math.cos(pitch));cam.lookAt(0,1,0)
  missing.position.y=number.position.y=1.29+Math.sin(t*1.8)*.092;missing.rotation.y=.68+.22*Math.sin(t)
  for(const m of movers)m.s.position.copy(m.path.getPoint((m.offset+t*m.speed)%1))
  renderer.render(scene,cam)
  const locs=anchors.map(a=>a.getWorldPosition(v()).project(cam)).map(a=>[w*(1+a.x)/2,h*(1-a.y)/2])
  pins.forEach((p,i)=>{
   let [x,y]=locs[i];x=T.MathUtils.clamp(x,p.offsetWidth/2+12,w-p.offsetWidth/2-12);y=Math.max(46,y)
   for(let j=0;j<i;j++)if(Math.abs(locs[j][0]-x)<p.offsetWidth&&Math.abs(locs[j][1]-y)<39)y=locs[j][1]+41
   locs[i]=[x,y];p.style.left=x+'px';p.style.top=(y-(w>500?10:0))+'px'
  })
 }
}
