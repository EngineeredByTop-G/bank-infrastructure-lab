// npm install --no-save playwright-core@1.66.1
// Use installed Chrome or Edge, or Playwright's matching Firefox or WebKit binaries.
// Run one or more with node responsive-checks.cjs chrome edge firefox webkit
const pw=require('playwright-core'),assert=require('node:assert/strict')
const github='https://github.com/EngineeredByTop-G', live='https://engineeredbytop-g.github.io/'
const launch=engine=>{
 const chromium=['chrome','edge','chromium'].includes(engine)
 const executablePath=process.env[engine.toUpperCase()+'_PATH']
 const channel=!executablePath && chromium && engine!=='chromium'?(engine==='edge'?'msedge':'chrome'):undefined
 return (chromium?pw.chromium:pw[engine]).launch({executablePath,channel,headless:true,timeout:30000,
  args:chromium?['--enable-unsafe-swiftshader','--use-angle=swiftshader','--disable-background-networking']:[]})
}
const sizes=[[320,568],[360,780],[390,844],[430,932],[540,720],[667,375],[740,360],[760,1024],[768,1024],[820,1180],[844,390],[940,790],[941,790],[1024,768],[1280,720],[1440,900],[1920,1080]]
const target=process.env.TEST_SITE||live+'banking/'
async function verify(engine){
 const b=await launch(engine)
 try{
 const p=await b.newPage({viewport:{width:390,height:844},reducedMotion:'reduce'})
 p.setDefaultTimeout(19000)
 const errors=[]
 p.on('pageerror',e=>errors.push(e.message.slice(0,140)))
 await p.goto(target,{waitUntil:'domcontentloaded',timeout:30000})
 await p.waitForSelector('#scene canvas[data-ready=yes], #scene img.fallback',{timeout:25000})
 await p.waitForSelector('.series')
 await p.evaluate(()=>document.fonts.ready)
 const renderer=await p.locator('#scene').evaluate(e=>e.querySelector('canvas')?'WebGL':'static fallback')
 console.log(engine,b.version(),renderer)
 const failures={}
 for(const [width,height] of sizes){
  await p.setViewportSize({width,height})
  const outcome=await p.evaluate(async()=>{
   const issues=new Set()
   const $=s=>document.querySelector(s)
   const rect=el=>el.getBoundingClientRect()
   function check(s){
    const el=$(s);if(!el||!el.clientWidth)return
    if(el.scrollWidth>el.clientWidth+2)issues.add(s+' clips by '+(el.scrollWidth-el.clientWidth))
   }
   function collide(a,b){
    const e=$(a),f=$(b)
    if(!e||!f||!e.clientWidth||!f.clientWidth)return
    const x=rect(e),y=rect(f)
    if(Math.min(x.right,y.right)>Math.max(x.left,y.left)+1&&Math.min(x.bottom,y.bottom)>Math.max(x.top,y.top)+1)issues.add(a+' hits '+b)
   }
   for(const s of ['body','.bar','.feature','.intro','.intro .actions','.indexbar','.indexlinks','.systems','.bench','.series','.filters','.proof','footer .wrap','.case h2','.case p','.case .actions'])check(s)
   const card=rect($(".case"))
   for(const el of document.querySelectorAll(".case h2,.case p,.case .actions button"))if(rect(el).right>card.right+.5||rect(el).left<card.left-.5)issues.add("incident content clipped")
   for(const pair of [['.brand','nav'],['.brand','.social'],['nav','.social'],['.indexlinks','.model-controls'],['.intro h1','.model-controls'],['.case p','.case .orbit']])collide(...pair)
   for(const tab of document.querySelectorAll('.systems button')){
    tab.click()
    for(const s of ['body','#lab','.labhead','.panel','.visual','.settings','.verdict','.packets','#lab table','.metarow'])check(s)
   }
   $('#start').click()
   for(let i=0;i<200&&!$('#branch');i++)await new Promise(resolve=>setTimeout(resolve,25))
   if(!$('#branch'))throw Error('tour did not open')
   for(const n of [0,2,5,6]){
    $('[data-frame="'+n+'"]').click()
    for(const s of ['dialog','#movie','.filmbar','.filmtools','.filmfoot','.reel','.exhibit','.story','.choices'])check(s)
    collide('#stage','.story');collide('#stage','.filmtools')
    const select=$('#branch'),css=getComputedStyle(select)
    const c=document.createElement('canvas').getContext('2d')
    c.font=[css.fontWeight,css.fontSize,css.fontFamily].join(' ')
    const room=select.clientWidth-parseFloat(css.paddingLeft)-parseFloat(css.paddingRight)
    if([...select.options].some(o=>c.measureText(o.text).width>room+1))issues.add('outcome label too wide for '+Math.round(room))
   }
   $('#close').click()
   await new Promise(resolve=>setTimeout(resolve,24))
   return [...issues]
  })
  if(outcome.length)failures[width]=outcome

 }
 if(Object.keys(failures).length||errors.length){console.log('FLAG',engine,JSON.stringify(failures),JSON.stringify(errors.slice(0,4)));process.exitCode=1}
 else console.log('PASS',engine,sizes.length,'sizes, hero, all three labs, tour and results')
 }finally{await b.close()}
}

async function checkProfile(engine){
 const b=await launch(engine)
 try{
 const p=await b.newPage({viewport:{width:1260,height:880},reducedMotion:'no-preference'})
 p.setDefaultTimeout(20000)
 await p.goto(github,{waitUntil:'domcontentloaded',timeout:35000})
 const article=p.locator('article.markdown-body').first()
 await article.waitFor()
 const imgs=article.locator('picture img')
 if(await imgs.count()!==6)console.log('article', (await article.innerHTML()).slice(0,900))
 assert.equal(await imgs.count(),6)
 const urls=await article.locator('a').evaluateAll(links=>links.map(a=>a.href))
 for(const part of ['','network/','banking/','cipheraudit/','darkpulse/','regulabot/','banking/#watch','register/','change-lab/','feed-recovery/'])assert.ok(urls.includes(live+part),part)
 for(const project of ['bank-infrastructure-lab','Enterprise-network-Financial-HQ','CipherAudit','DarkPulse','RegulaBot'])assert.ok(urls.includes(github+'/'+project),project)
 assert.ok(!urls.includes(live+'interface/'))
 const loaded=async(width,still=false)=>{await imgs.evaluateAll(els=>{for(const e of els)e.loading='eager'})
 await p.waitForFunction(({pixels,still})=>{
  const images=[...document.querySelectorAll('article picture img')]
  return images.length===6 && images.every(i=>i.complete && i.naturalWidth===pixels && i.currentSrc.includes('-still.webp')===still)
 },{pixels:width<=940?760:1200,still},{timeout:35000})
 return imgs.evaluateAll(els=>els.map(e=>[e.currentSrc.split('/').pop(),e.naturalWidth,e.naturalHeight,e.closest('a')?.getAttribute('href')]))}
 let mode=''
 for(const [width,height] of sizes){
  await p.setViewportSize({width,height})
  const group=width<=940?'small':'wide'
  if(mode!==group){
   const arr=await loaded(width)
   console.log(engine,group,arr.map(a=>a[0]+'='+a[1]).join(' '))
   for(const [i,[name,w,h,link]] of arr.entries()){
    assert.equal(w,width<=940?760:1200)
    assert.ok(h>0)
    assert.equal(link,live+['','network/','banking/','cipheraudit/','darkpulse/','regulabot/'][i])
   }
   mode=group
  }
  const problem=await article.evaluate(a=>{
   const frame=a.getBoundingClientRect()
   const images=Array.from(a.querySelectorAll('picture img'),img=>img.getBoundingClientRect())
   if(a.scrollWidth>a.clientWidth+1||frame.left<0||frame.right>innerWidth+1)return [frame.x,frame.width,innerWidth,a.scrollWidth,a.clientWidth]
   if(images.some(b=>b.width<a.clientWidth-4||b.bottom-b.top<44||b.x<frame.x-1||b.right>frame.right+1))return images.map(b=>[b.x,b.width,b.height])
   if(images.some((b,i)=>i&&b.y<images[i-1].bottom))return 'overlap'
   const links=[...a.querySelectorAll('p[align=center] a')]
   if(links.length&&Math.max(...links.map(t=>t.getBoundingClientRect().top))-Math.min(...links.map(t=>t.getBoundingClientRect().top))>9)return 'navigation wrapped'
   return null
  })
  if(problem)throw Error(engine+' '+width+' '+JSON.stringify(problem))

 }
 await p.setViewportSize({width:1240,height:900})
 await article.evaluate(e=>e.scrollIntoView({block:'start'}))
 await p.waitForTimeout(450)
 const snap=async()=>imgs.first().screenshot({timeout:15000})
 const a=await snap();await p.waitForTimeout(680)
 assert.ok(!a.equals(await snap()),'hero animation frozen')
 for(const w of [1240,390]){
  await p.setViewportSize({width:w,height:840})
  await p.emulateMedia({reducedMotion:'reduce'})
  const items=await loaded(w,true)
  assert.ok(items.every(([src,n])=>n===(w===390?760:1200)&&src.includes('-still.webp')),JSON.stringify(items))
 }
 console.log('PASS',engine,b.version(),'profile',sizes.length,'widths, 6 linked images, animation, reduced-motion sources and project links')
 }finally{await b.close()}
}

;(async()=>{
 const list=process.argv.slice(2)
 for(const engine of list.length?list:['chrome']){
  for(const test of [checkProfile,verify]){
   try{await test(engine)}catch(err){console.error('FAIL',engine,test.name,err.message.slice(0,500));process.exitCode=1}
  }
 }
})()
