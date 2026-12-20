const {chromium}=require('playwright-core')
const assert=require('node:assert/strict')
const url=process.argv[2]||'http://127.0.0.1:8139/'
;(async()=>{
const browser=await chromium.launch({executablePath:process.env.CHROME_PATH,channel:process.env.CHROME_PATH?undefined:'chrome',args:['--enable-unsafe-swiftshader','--use-angle=swiftshader','--disable-background-networking']})
const errors=[]
try{
const p=await browser.newPage({viewport:{width:1360,height:900},reducedMotion:'reduce'})
p.setDefaultTimeout(18000)
p.on('pageerror',e=>errors.push(e.message));p.on('response',r=>{if(r.status()>=400)errors.push(r.status()+' '+r.url())})
const l=s=>p.locator(s),click=s=>l(s).click(),has=async(s,str)=>assert.ok((await l(s).innerText()).includes(str),str+' in '+s+' actual '+await l(s).innerText())
const layout=async()=>assert.ok(await p.evaluate(()=>document.body.scrollWidth<=innerWidth+1),'overflow '+JSON.stringify(p.viewportSize()))
await p.goto(url,{waitUntil:'domcontentloaded',timeout:30000})
await p.waitForSelector('canvas')
await p.waitForSelector('.series')
await p.waitForSelector('canvas[data-ready=yes]')
console.log('PASS site, data and WebGL initialization')
const pin=()=>l('canvas').getAttribute('data-rotation'),start=await pin()
const box=await l('canvas').boundingBox()
const x=box.x+box.width/2,y=box.y+box.height/2
await p.mouse.move(x,y);await p.mouse.down();await p.mouse.move(x+96,y+30,{steps:5});await p.mouse.up()
await p.waitForFunction(v=>document.querySelector('canvas').dataset.rotation!==v,start)
await click('#home');await p.waitForFunction(v=>document.querySelector('canvas').dataset.rotation===v,start)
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
assert.deepEqual(errors,[])
console.log('PASS no HTTP or page errors · '+url)
}finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
