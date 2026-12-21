const {chromium}=require('playwright-core')
const assert=require('node:assert/strict')
const url=process.argv[2]||'http://127.0.0.1:8139/'
;(async()=>{
const browser=await chromium.launch({executablePath:process.env.CHROME_PATH,channel:process.env.CHROME_PATH?undefined:'chrome',args:['--enable-unsafe-swiftshader','--use-angle=swiftshader','--disable-background-networking']})
const errors=[]
try{
const p=await browser.newPage({viewport:{width:1360,height:900},reducedMotion:'reduce'})
p.setDefaultTimeout(60000)
const checkPage=page=>{
 page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,300))})
 page.on('pageerror',e=>errors.push(e.message));page.on('response',r=>{if(r.status()>=400)errors.push(r.status()+' '+r.url())})
}
checkPage(p)
const l=s=>p.locator(s),click=s=>l(s).click(),has=async(s,str)=>assert.ok((await l(s).innerText()).includes(str),str+' in '+s+' actual '+await l(s).innerText())
const layout=async()=>assert.ok(await p.evaluate(()=>document.body.scrollWidth<=innerWidth+1),'overflow '+JSON.stringify(p.viewportSize()))
await p.goto(url,{waitUntil:'domcontentloaded',timeout:30000})
await p.waitForSelector('canvas')
await p.waitForSelector('.series')
assert.equal(await l('#current:visible').count(),0,'reduced motion starts without continuous particles')
await p.waitForSelector('canvas[data-ready=yes]')
console.log('PASS site, data and WebGL initialization')
const pin=()=>l('#scene canvas').getAttribute('data-rotation'),start=await pin()
const box=await l('#scene canvas').boundingBox()
const x=box.x+box.width/2,y=box.y+box.height/2
await p.mouse.move(x,y);await p.mouse.down();await p.mouse.move(x+96,y+30,{steps:5});await p.mouse.up()
await p.waitForFunction(v=>document.querySelector('#scene canvas').dataset.rotation!==v,start)
await click('#home');await p.waitForFunction(v=>document.querySelector('#scene canvas').dataset.rotation===v,start)
await click('#motion');await click('#motion')
console.log('PASS drag, reset camera and motion')
await click('#start')
await p.waitForSelector('#stage canvas[data-pose=present]')
await has('#movietitle','Which book')
await has('#voice','Voice off')
await click('[data-frame="3"]');await has('#tryProject','Try Change Lab')
await click('#tryProject');await has('#labtitle','Test a route change')
assert.equal(await l('dialog').count(),1)
assert.equal(await l('dialog').isVisible(),false)
await p.waitForSelector('#scene canvas')
await click('.explore')
await p.waitForFunction(()=>Math.abs(document.querySelector('#projects').getBoundingClientRect().top)<50)
console.log('PASS guided tour, independent entry, jump to a lab and restored portrait')
await click('.pin[data-lab="0"]')
for(const [i,outcome] of ['HOLD_RECONCILIATION','HOLD_INSUFFICIENT','PENDING_SYNC','ELIGIBLE'].entries()){
 if(i>0)await click('#advance')
 await has('#result',outcome)
}
await l('#qty').fill('55');await has('#result','HOLD_INSUFFICIENT')
await click('#reset');await has('#result','HOLD_RECONCILIATION')
console.log('PASS Register, 4 stages, amount and reset')
await click('.systems [data-lab="1"]')
for(const flag of ['standby','quorum','clean','rollback']){
 await click('#'+flag);await has('.verdict','DEFER');assert.ok(await l('#switch').isDisabled());await click('#'+flag);await has('.verdict','APPROVE')
}
await click('#switch');await has('.verdict','VERIFIED')
for(let n=1;n<=3;n++){await click('#stall');await has('.verdict',n===3?'ROLLBACK':'WATCH')}
await click('#switch');await has('.verdict','APPROVE')
console.log('PASS Change Lab, 4 deferrals, failover, stall threshold and restoration')
await click('.systems [data-lab="2"]')
const scenarios={missing:'GAPPED',burst:'GAPPED',unavailable:'GAPPED',reorder:'CURRENT',duplicate:'CURRENT',conflict:'CONFLICT',unknown:'HEAD_UNKNOWN'}
for(const [key,state] of Object.entries(scenarios)){
 await l('#scenario').selectOption(key);await has('.verdict',state)
 if(state==='GAPPED'){
  await click('#recover');await has('.verdict',key==='unavailable'?'INCOMPLETE':'CURRENT_THROUGH(19)')
 }
}
await l('#scenario').selectOption('reorder')
for(let i=0;i<3;i++) await click('#nextpkt')
await has('.packets','Buffered')
console.log('PASS Feed Recovery, 7 scenarios, replay, duplicates and out-of-order buffering')
await has('#plot','747 / 15,000');await has('#plot','15,000 / 15,000')
for(const r of ['1000','5000'])for(const n of ['256','6000'])for(const loss of ['healthy','A100','burst']){
 await l('#rate').selectOption(r);await l('#limit').selectOption(n);await l('#loss').selectOption(loss)
 assert.equal(await l('.series').count(),3);assert.ok(!/NaN|Infinity/.test(await l('#plot').innerText()))
}
console.log('PASS 12 benchmark configurations and burst-loss comparison')
await click('[data-investigate]');await p.waitForSelector('#branch')
for(let i=0;i<7;i++){
 const correct=[1,0,0,1,0,1,0][i]
 await click('[data-answer="'+(1-correct)+'"]');assert.ok(await l('#next').isDisabled())
 await click('[data-answer="'+correct+'"]');assert.ok(await l('#next').isEnabled())
 if(i<6)await click('#next')
}
await click('[data-mode=watch]')
await click('[data-frame="3"]')
for(let i=0;i<4;i++){
 await l('#branch').selectOption(''+i);await has('.story',i?'SIMULATED':'ROUTED');await has('.story',['642.7','559.9','563.3','573.4'][i])
}
await click('[data-frame="6"]')
for(let i=0;i<4;i++){
 await l('#branch').selectOption(''+i);await has('.exhibit',['ELIGIBLE','PENDING_SYNC','HOLD_CONFLICT','PENDING_SYNC'][i])
}
await click('#back');await click('#next');await click('#next')
await has('.finale','108');await has('.finale','We waited for confirmation')
await click('#back');await click('#next');await click('#results')
await p.waitForFunction(()=>document.querySelector('#evidence').getBoundingClientRect().top<50)
console.log('PASS results scene, outcome-specific review and evidence navigation')
console.log('PASS investigate mode, 7 wrong and 7 correct choices, all 4 recorded outcomes')
for(const width of [320,390,768,1024,1440]){
 await p.setViewportSize({width,height:850})
 for(let k=0;k<3;k++){await click('.systems [data-lab="'+k+'"]');await layout()}
}
await p.setViewportSize({width:390,height:844})
await click('#menu');await click('nav [data-film]');await p.waitForSelector('#branch');await layout()
if(process.env.SAVE_PREVIEW)await p.screenshot({path:'movie-mobile.png'})
await click('#auto');await click('#auto');await p.keyboard.press('Escape')
await p.goto(url+'?flat=1#feed-recovery',{timeout:24000});await p.waitForSelector('#scene img.fallback')
assert.ok(await l('#scene .fallback').evaluate(e=>e.naturalWidth>0))
await has('h2#labtitle','Recover the stream')
await click('.pin[data-lab="1"]');await has('#labtitle','Test a route change')
console.log('PASS widths 320, 390, 768, 1024 and 1440, mobile menu, player, accessible fallback, deep link')
await click('#start');await p.waitForSelector('#stage .fallback');await click('#next')
await has('#movietitle','Three units short')
await click('#close')
await p.emulateMedia({reducedMotion:'no-preference'})
await p.goto(url+'#watch',{timeout:30000})
await p.waitForSelector('#stage canvas[data-pose=walk]',{timeout:30000})
await p.waitForSelector('#stage canvas[data-pose=present]',{timeout:30000})
await click('[data-frame="2"]')
await p.waitForSelector('#stage canvas[data-pose=walk]')
await click('#close')
await p.waitForSelector('#scene canvas[data-pose=portrait]')
console.log('PASS fallback captions, direct tour link, animated walk, presentation and return')
// Verify the real rendering slot throughout a return trip. The presenter must
// never be a fixed overlay or show a walking frame outside the tour.
const contained=async(page,reading=false)=>{
 await page.waitForFunction(()=>document.querySelector('#model #scene canvas')?.dataset.pose==='portrait')
 const values=await page.evaluate(()=>{
  const canvas=document.querySelector('#scene canvas'),box=canvas.getBoundingClientRect(),slot=document.querySelector('#model').getBoundingClientRect()
  const field=document.querySelector('canvas#current')
  const inert=field&&field.inert&&field.getAttribute('aria-hidden')==='true'&&getComputedStyle(field).pointerEvents==='none'&&+getComputedStyle(field).zIndex<0
  return {count:document.querySelectorAll('canvas:not(#current)').length,inert,
   fixed:[...document.querySelectorAll('body *')].some(el=>el!==field&&getComputedStyle(el).position==='fixed'&&el.getClientRects().length&&!el.closest('dialog')),
   inside:['top','left','width','height'].every(key=>Math.abs(box[key]-slot[key])<1),
   above:box.bottom<=1,opacity:getComputedStyle(canvas).opacity}
 })
 assert.equal(values.count,1)
 assert.equal(values.inert,true)
 assert.equal(values.fixed,false)
 assert.equal(values.inside,true)
 if(reading)assert.equal(values.above,true)
 else assert.equal(values.opacity,'1')
}
await p.setViewportSize({width:1360,height:838})
await p.goto(url,{timeout:30000})
await p.waitForSelector('canvas[data-ready=yes]')
await p.mouse.move(1160,220)
await p.waitForFunction(()=>+document.querySelector('#scene canvas').dataset.look>.1)
await l('#start').hover()
await p.waitForFunction(()=>+document.querySelector('#scene canvas').dataset.look<-.55)
await contained(p)
await p.mouse.move(1190,350)
await p.waitForFunction(()=>+document.querySelector('#scene canvas').dataset.look>.17)
await p.waitForFunction(()=>Math.abs(+document.querySelector('#scene canvas').dataset.look)<.05)
await click('#motion')
assert.equal(await l('#current').isVisible(),false)
await p.mouse.move(100,300)
await p.waitForTimeout(280)
assert.equal(+await l('#scene canvas').getAttribute('data-look'),0)
await click('#motion')
await l('#start').focus()
await p.keyboard.press('Tab')
await p.waitForFunction(()=>+document.querySelector('#scene canvas').dataset.look<-.25)
console.log('PASS left and right gaze, idle settling, pause and keyboard focus')
const fieldAt=async(page,name)=>page.waitForFunction(value=>document.querySelector('#current')?.dataset.stage===value,name)
await fieldAt(p,'opening')
await p.evaluate(()=>window.scrollTo({top:innerHeight*.47,behavior:'instant'}))
await fieldAt(p,'transition')
await p.evaluate(()=>window.scrollTo({top:0,behavior:'instant'}))
await fieldAt(p,'opening')
await click('.explore')
await p.waitForFunction(()=>document.querySelector('#projects').getBoundingClientRect().top<28)
for(const id of ['projects','incident','evidence']){
 await p.evaluate(id=>document.getElementById(id).scrollIntoView({behavior:'instant'}),id)
 await fieldAt(p,id==='evidence'?'results':id)
 await p.mouse.move(850,400)
 await contained(p,true)
 if(id==='projects'){
  for(const n of [1,2,0]){
   await l('.systems [data-lab="'+n+'"]').hover()
   await p.waitForFunction(k=>document.querySelector('#current').dataset.lab===String(k),n)
   await click('.systems [data-lab="'+n+'"]')
   assert.equal(await l('.systems [data-lab="'+n+'"]').getAttribute('aria-pressed'),'true')
  }
  await p.mouse.move(40,250)
  await fieldAt(p,'projects')
  const sample=async()=>p.screenshot({clip:{x:760,y:60,width:400,height:224}})
  const first=await sample()
  await p.waitForTimeout(420)
  assert.ok(!first.equals(await sample()),'particle formation must move at rest')
 }
}
await p.evaluate(()=>window.scrollTo({top:document.body.scrollHeight,behavior:'instant'}))
await fieldAt(p,'footer')
await contained(p,true)
await p.evaluate(()=>window.scrollTo({top:0,behavior:'instant'}))
await fieldAt(p,'opening')
await contained(p)
console.log('PASS animated backdrop, scroll transitions both ways, three interactive formations, incident, results, footer and input isolation')
await click('#start')
await p.waitForSelector('#stage canvas[data-pose=walk]')
await p.mouse.move(1200,420)
await p.waitForFunction(()=>+document.querySelector('#stage canvas').dataset.look>.05)
await p.keyboard.press('Escape')
await p.waitForSelector('#scene canvas[data-pose=portrait]')
await contained(p)
console.log('PASS fixed portrait framing, unobstructed labs, incident and results, return to top and exit from tour')
const mobile=await browser.newPage({viewport:{width:390,height:844},isMobile:true,hasTouch:true,deviceScaleFactor:1})
checkPage(mobile)
await mobile.goto(url,{timeout:30000})
await mobile.waitForSelector('canvas[data-ready=yes]')
await mobile.locator('.explore').tap()
await mobile.waitForFunction(()=>document.querySelector('#projects').getBoundingClientRect().top<50)
await contained(mobile,true)
await fieldAt(mobile,'projects')
await mobile.locator('#advance').tap()
assert.match(await mobile.locator('#result').innerText(),/HOLD_INSUFFICIENT/)
for(const [id,stage] of [['incident','incident'],['evidence','results']]){
 await mobile.evaluate(id=>document.querySelector('#'+id+' .orbit').scrollIntoView({block:'center',behavior:'instant'}),id)
 await fieldAt(mobile,stage)
 await contained(mobile,true)
}
await mobile.evaluate(()=>scrollTo({top:0,behavior:'instant'}))
await fieldAt(mobile,'opening')
await contained(mobile)
await mobile.locator('#motion').tap()
await mobile.locator('.explore').tap()
await contained(mobile,true)
await mobile.evaluate(()=>scrollTo({top:0,behavior:'instant'}))
await contained(mobile)
await mobile.close()
console.log('PASS emulated touch navigation, lab action, active and paused scroll returns')
assert.deepEqual(errors,[])
console.log('PASS no HTTP or page errors · '+url)
}finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
