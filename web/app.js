import {reconcile,route,patterns,receive} from './engine.js'
const $=s=>document.querySelector(s),all=s=>[...document.querySelectorAll(s)]
const drawings={
 db:'<ellipse cx="12" cy="5" rx="9" ry="3.5"/><path d="M3 5v14a9 3.5 0 0 0 18 0V5M3 12a9 3.5 0 0 0 18 0"/>',
 net:'<rect x="9" y="2" width="6" height="6" rx="1"/><rect x="2" y="16" width="6" height="6" rx="1"/><rect x="16" y="16" width="6" height="6" rx="1"/><path d="M12 8v4M5 16v-4h14v4"/>',
 waves:'<path d="M2 12h2l2-6 3 13 4-17 3 20 3-13 1 3h2"/>',
 play:'<path fill="currentColor" stroke="none" d="M5 3a1 1 0 011.6-1L22 11a1.2 1.2 0 010 2L6.6 22A1 1 0 015 21Z"/>',
 layers:'<path d="M2 7l10-5 10 5-10 5zM2 12l10 5 10-5M2 17l10 5 10-5"/>',
 github:'<path stroke="none" fill="currentColor" d="M12 .8a11.4 11.4 0 00-3.6 22.2c.6.1.8-.24.8-.55V20c-3.2.7-3.87-1.37-3.87-1.37-.52-1.3-1.27-1.65-1.27-1.65-1.03-.72.08-.7.08-.7 1.14.08 1.74 1.16 1.74 1.16 1.02 1.76 2.69 1.25 3.35.95.1-.74.4-1.25.73-1.54-2.56-.29-5.24-1.28-5.24-5.7 0-1.26.44-2.29 1.18-3.09-.12-.3-.51-1.47.11-3.06 0 0 .97-.31 3.16 1.18a11 11 0 015.75 0c2.2-1.49 3.16-1.18 3.16-1.18.63 1.59.24 2.76.12 3.06.73.8 1.18 1.83 1.18 3.09 0 4.43-2.7 5.4-5.26 5.69.41.36.78 1.06.78 2.14v3.46c0 .32.2.66.79.55A11.4 11.4 0 0012 .8Z"/>',
 linkedin:'<path fill="currentColor" stroke="none" fill-rule="evenodd" d="M3 1h18q2 0 2 2v18q0 2-2 2H3q-2 0-2-2V3q0-2 2-2zm1.3 8.2v10.3h3.1V9.2zm1.55-5a1.8 1.8 0 100 3.6 1.8 1.8 0 000-3.6zm3.7 5v10.3h3.17v-5.1c0-3.2 3.97-3.47 3.97 0v5.1H20v-6c0-5.37-5.1-5.33-7.33-3V9.2Z"/>',
 pause:'<path stroke-width="4" d="M8 5v14M16 5v14"/>',
 home:'<path d="M3 9V4h5M16 4h5v5M3 15v5h5M16 20h5v-5"/><circle cx="12" cy="12" r="3"/>',
 rotate:'<ellipse cx="12" cy="12" rx="10" ry="4.5"/><path d="M12 3a4 9 0 010 18 4 9 0 010-18Z"/>',
 reset:'<path d="M3 11a9 9 0 119 10 9 9 0 01-7-3M3 3v8h7"/>',code:'<path d="M7 6l-6 6 6 6m10-12 6 6-6 6M14 4l-4 16"/>',
 menu:'<path d="M3 6h18M3 12h18M3 18h18"/>',close:'<path d="M5 5l14 14M19 5L5 19"/>',search:'<circle cx="10" cy="10" r="7"/><path d="M15 15l6 6"/>'
}
const icon=window.icon=key=>'<svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round">'+drawings[key]+'</svg>'
all('[data-icon]').forEach(e=>e.innerHTML=icon(e.dataset.icon))
$('#menu').onclick=()=>$('#menu').setAttribute('aria-expanded',$('nav').classList.toggle('open'))
all('nav a').forEach(a=>a.addEventListener('click',()=>{$('nav').classList.remove('open');$('#menu').setAttribute('aria-expanded','false')}))
const project=['Register','Change Lab','Feed Recovery'], slugs=['register','change-lab','feed-recovery']
let current=0,stage=0,qty=51,net,pattern='missing',count=3,replayed=false
const lab=$('#lab')
const button=(id,text,disabled=false,primary=true)=>'<button id="'+id+'" class="'+(primary?'primary':'')+'" '+(disabled?'disabled':'')+'>'+text+'</button>'
function reset(){
 stage=0;qty=51;net={standby:true,clean:true,quorum:true,rollback:true,changed:false,stalls:0};pattern='missing';count=3;replayed=false;show()
}
function change(i,scroll=true){
 current=i;show()
 if(scroll){history.replaceState(null,'','#'+slugs[i]);$('#projects').scrollIntoView()}
}
function show(){
 all('.systems button').forEach((b,i)=>b.setAttribute('aria-pressed',current===i))
 $('#tech').textContent=['C# · .NET · SQLite','FRRouting · Linux · Terraform','C++20 · UDP · File replay'][current]
 $('#labtitle').textContent=['Reconcile the books','Test a route change','Recover the stream'][current]
 $('#src').href='https://github.com/EngineeredByTop-G/bank-infrastructure-lab/tree/main/'+slugs[current]
 ;[register,network,feed][current]()
}
all('[data-lab]').forEach(b=>b.onclick=()=>change(Number(b.dataset.lab)))
$('#reset').onclick=reset
const verdict=(key,why)=>'<div class="verdict '+(/ELIGIBLE|VERIFIED|APPROVE|CURRENT/.test(key)?'pass':'')+'"><strong>'+key+'</strong><p>'+why+'</p></div>'
function table(s){
 return '<table><thead><tr><th>Client</th><th>Official</th><th>Mirror</th><th>Delta</th></tr></thead><tbody>'+['A','B','C','Total'].map((a,i)=>'<tr><th>'+a+'</th><td>'+(s.official[i]??100)+'</td><td>'+(s.mirror[i]??100)+'</td><td class="'+(s.delta[i]?'warn':'ok')+'">'+(s.delta[i]>0?'+':'')+(s.delta[i]??0)+'</td></tr>').join('')+'</tbody></table>'
}
function register(){
 let s=reconcile(stage,qty)
 lab.innerHTML='<div class="visual"><div class="metarow"><span>FUND · Event '+s.cut+'</span><span>Mirror at '+s.applied+'</span></div>'+table(s)+'<p class="note">Delta equals mirror minus official. Only compare aligned events for a decision.</p></div><div class="panel"><label for="qty">Client A requests <output id="quantity">'+qty+'</output> units</label><input aria-label="Client A requested units" type="range" id="qty" min="40" max="60" value="'+qty+'"><div id="result" aria-live="polite"></div>'+button('advance',['Repair mirror at 18','Commit TX19 once','Replay event 19','Start over'][stage])+'</div>'
 function update(){
  s=reconcile(stage,qty)
  $('#quantity').textContent=qty
  $('#result').innerHTML=verdict(s.outcome,({HOLD_RECONCILIATION:'The totals agree, but all three balances differ. Rebuild the mirror from committed events.',PENDING_SYNC:'TX19 moved three units from B to A. Both feed copies are missing. Wait for the mirror to catch up.',HOLD_INSUFFICIENT:'Both books agree. A has '+s.official[0]+' units, '+(qty-s.official[0])+' short of this request.',ELIGIBLE:'The books agree. A holds enough for this request. This is a fresh eligibility check.'})[s.outcome])
 }
 $('#qty').oninput=e=>{qty=+e.target.value;update()};update()
 $('#advance').onclick=()=>{stage=(stage+1)%4;register();$('#advance').focus({preventScroll:true})}
}
function topology(changed,standby,quorum){
 const route=(d,on,bad)=>'<path d="'+d+'" class="'+(bad?'bad':on?'flow':'path')+'"/>'
 return '<svg role="img" aria-label="Route from R1 through '+(changed?'R3':'R2')+' to R4" class="topology" viewBox="0 0 440 188">'+route('M60 94 169 34H262L380 94',!changed,false)+route('M60 94 169 154H262L380 94',changed,!standby)+[[60,94,'R1'],[220,34,'R2'],[220,154,'R3'],[380,94,'R4']].map(([x,y,name],i)=>'<g transform="translate('+x+' '+y+')"><rect x="-31" y="-22" width="62" height="44" rx="8"/><text y="6">'+name+'</text></g>').join('')+'</svg><div class="metarow"><span>Path via '+(changed?'R3':'R2')+'</span><span>Votes '+(quorum?'3':'2')+' / 4</span></div>'
}
function network(){
 const [decision,why]=route(net), back=decision==='ROLLBACK'
 lab.innerHTML='<div class="visual"><div class="metarow"><span>Client to settlement</span><span>'+net.stalls+' stalled probes</span></div>'+topology(net.changed,net.standby,net.quorum)+'<p class="note">R2 costs 20. R3 costs 60. Three of four members must vote to commit.</p></div><div class="panel"><div class="settings">'+[['standby','R3 two-way canary'],['quorum','Three votes'],['clean','Queue empty'],['rollback','Rollback ready']].map(([k,title])=>'<label><input type="checkbox" id="'+k+'" '+(net[k]?'checked ':'')+(net.changed?'disabled':'')+'>'+title+'</label>').join('')+'</div>'+verdict(decision,why)+'<div class="actions">'+button('switch',net.changed?'Restore R2':'Withdraw R2',decision==='DEFER')+(net.changed?button('stall','Stall one probe',back,false):'')+'</div></div>'
 all('.settings input').forEach(el=>el.onchange=()=>{net[el.id]=el.checked;network();$('#'+el.id).focus({preventScroll:true})})
 $('#switch').onclick=()=>{net.changed=!net.changed;net.stalls=0;network()}
 if($('#stall'))$('#stall').onclick=()=>{net.stalls++;network()}
}
function packets(seen,cursor,range,conflict=false){
 return '<div class="packets">'+[16,17,18,19].map(n=>'<span class="'+(n===19&&conflict?'missing':n<=cursor?'done':seen.has(n)?'wait':'missing')+'">'+n+'<small>'+(n===19&&conflict?'Conflict':n<=cursor?'Applied':seen.has(n)?'Buffered':'Missing')+'</small></span>').join('')+'</div>'
}
function feed(){
 const [,input,head]=patterns[pattern],s=receive(pattern,count,replayed),full=count>=input.length
 const why=({GAPPED:'Request only the missing range ['+s.range.join(', ')+']. Later events stay buffered.',CONFLICT:'Two copies claim the same ID with different contents. The trusted mirror remains at 18.',HEAD_UNKNOWN:'All four arrived, but no authoritative head proves the stream is complete.',INCOMPLETE:'The retry budget is exhausted. Keep the request pending.'})[s.state]||'Every sequence is present. Late duplicates cannot change balances.'
 lab.innerHTML='<div class="visual"><div class="metarow"><span>Cursor '+s.cursor+'</span><span>Head '+(head||'unknown')+'</span></div>'+packets(s.seen,s.cursor,s.range,s.state==='CONFLICT')+'<div class="metarow"><span>A / B / C · '+s.held.join(' / ')+'</span><span>'+s.duplicates+' duplicates</span></div><div class="log">'+s.log.slice(-4).join('<br>')+'</div></div><div class="panel"><label>Delivery scenario<select id="scenario">'+Object.entries(patterns).map(([k,[name]])=>'<option value="'+k+'" '+(k===pattern?'selected':'')+'>'+name+'</option>').join('')+'</select></label>'+verdict(full?s.state:'RECEIVING',full?why:'Read the next copy and release only a contiguous sequence.')+'<div class="actions">'+button('nextpkt',full?'Restart stream':'Read next copy',false,!full)+button('recover','Request replay',!full||!s.range.length||replayed)+'</div></div>'
 $('#scenario').onchange=e=>{pattern=e.target.value;count=patterns[pattern][1].length;replayed=false;feed();$('#scenario').focus({preventScroll:true})}
 $('#nextpkt').onclick=()=>{count=full?0:count+1;replayed=false;feed();$('#nextpkt').focus({preventScroll:true})}
 $('#recover').onclick=()=>{replayed=true;feed()}
}
reset()
function follow(){
 let i=slugs.indexOf(location.hash.slice(1))
 if(i>=0)change(i)
}
follow();window.onhashchange=follow
function fallback(){
 $('#scene').innerHTML='<img class="fallback" alt="Three banking systems linked by a missing event" src="model.png">'
 $('#model').classList.add('flat')
}
if(!new URLSearchParams(location.search).has('flat'))import('./scene.js').then(m=>m.drawLab(i=>i===3?openFilm(true):change(i))).catch(fallback)
else fallback()
const format=n=>n.toLocaleString('en-US')
async function benchmark(){
 let csv=await (await fetch('./trials.csv')).text(),[header,...lines]=csv.trim().split(/\r?\n/)
 const rows=lines.map(line=>Object.fromEntries(line.split(',').map((v,i)=>[header.split(',')[i],v])))
 $('#loss').innerHTML='<option value="healthy">None</option><option value="A100">Leg A out</option><option value="burst" selected>Burst</option>'
 function plot(){
  const found=rows.filter(r=>['rate','limit','loss'].every(k=>r[k]===$('#'+k).value))
  $('#plot').innerHTML=['single','dual','replay'].map((mode,i)=>{
   const rr=found.filter(r=>r.mode===mode),sum=k=>rr.reduce((n,r)=>n+Number(r[k]),0)
   const times=rr.filter(r=>+r.released>0).map(r=>+r.p99_ns/1e6),n=sum('released'),total=sum('expected')
   return '<div class="series"><strong>'+['One feed','Two feeds','Two + replay'][i]+'</strong><div><span style="width:'+100*n/total+'%"></span></div><b>'+format(n)+' / '+format(total)+'</b><small>'+(times.length?'p99 '+Math.min(...times).toFixed(3)+'–'+Math.max(...times).toFixed(3)+' ms':'No releases')+'</small></div>'
  }).join('')
 }
 all('.filters select').forEach(s=>s.onchange=plot);plot()
}
benchmark().catch(()=>$('#plot').textContent='Measurements could not load. Open the CSV below.')
// Seven decision points, four real end states. Playback uses the saved run, with no synthetic timings.
const film=$('dialog'),movie=$('#movie')
let tick, index=0, mode='watch', playing=false, branch=0,answer=-1,records
const alternatives=['Recovered','Replay offline','Conflict','No head']
const last=[
 ['A fresh check passes','One replay supplied EV19. A late copy was ignored. Both books now show 51, 29 and 20. This new decision is eligible.','Release 51','Repost TX19'],
 ['The gap stays open','Both replay attempts failed. The mirror is still at 18. An official balance of 51 alone cannot clear the request.','Assume delivery','Keep pending'],
 ['Two copies disagree','A competing payload claims EV19. The receiver reached 19, but the trusted mirror stays at 18. Freeze the decision for investigation.','Hold for conflict','Trust the latest'],
 ['No proof of completeness','Both books agree at 19. Without the authoritative head there is no proof that 19 is current. Wait for confirmation.','Release 51','Keep pending']
]
function frames(){
 const m=records[branch].metrics
 const profile=m.profile==='ROUTED_FIXTURE'?'Linux routing lab':'Portable simulation'
 return [
 ['The totals match','Client A asks for 51 FUND. Both books total 100, but the official register says 48 while the mirror says 54. Check each client before releasing anything.','Trust the total','Hold and compare',1],
 ['Repair the mirror','Replay through event 18 restores 48, 32 and 20. The books agree, but A is still three units short. Repairing evidence does not transfer funds.','Hold for funds','Release 51',0],
 ['Prove the standby','R3 passes a two-way canary. The last three probes committed, the configuration matches, the queue is empty and rollback is ready.','Withdraw R2','Remove both paths',0],
 ['Verify the new route',profile+' · R3 carries traffic both ways after '+m.verified_route_ms.toFixed(1)+' ms. Early reads missed '+m.early_reads_missed+' of '+m.early_reads_planned+'. A fresh commit verifies progress at '+m.first_verified_commit_ms.toFixed(1)+' ms.','Rely on HTTP alone','Verify a commit',1],
 ['The reply disappears','TX19 moves three units from B to A. The reply is lost. Looking up the same ID confirms a single committed EV19. Retrying that ID has no second effect.','Look up TX19','Create a new ID',0],
 branch===3?['The head is absent','The mirror is at 18. EV19 can still arrive, but the independent head is unavailable. A quiet feed cannot prove the last sequence.','Wait for proof','Assume complete',0]:['Both feeds miss 19','The register is at 19 and the mirror is at 18. The independent head exposes the missing final event, even with no later packet to reveal the gap.','Post TX19 again','Replay [19, 19]',1],
 [...last[branch],branch%2]
 ]
}
function stop(){clearTimeout(tick);playing=false}
function replayFrame(){
 clearTimeout(tick)
 const [title,description,one,two,correct]=frames()[index],quiz=mode==='investigate',solved=answer===correct
 const final=index===6, story=records[branch],dec=story.decisions[[0,1,1,1,2,2,3][index]]
 const outcome=index===2?'APPROVE':index===3?'VERIFIED':index===4?'COMMITTED':dec.outcome
 const drawing=index===2||index===3?topology(index===3,true,true):index===4?
 '<div class="receipt"><span>TX19 · B to A · 3 FUND</span><strong>Reply lost</strong><span>Lookup · '+story.instruction.lookup.state+'</span><span>Retry · Same EV19</span></div>':
 index===5||final?'<div class="metarow"><span>Head '+(story.head||'unknown')+'</span><span>Trusted mirror '+dec.applied+'</span></div>'+packets(new Set(),dec.applied,[],final&&branch===2)+'<div class="metarow"><span>A holds '+dec.held+'</span><span>Request 51</span></div>':table(reconcile(index,51))
 const choices=[one,two].map((txt,i)=>'<button class="'+(answer===i?(solved?'right':'wrong'):'')+'" data-answer="'+i+'">'+txt+'</button>').join('')
 movie.innerHTML='<div class="filmbar"><strong>Integrated incident</strong><button id="close" aria-label="Close incident">'+icon('close')+'</button></div><div class="progress">'+frames().map(([t],i)=>'<button title="'+t+'" aria-label="Step '+(i+1)+'" data-frame="'+i+'" class="'+(i<=index?'on':'')+'"></button>').join('')+'</div><div class="filmtools"><div class="switch">'+['watch','investigate'].map(m=>'<button data-mode="'+m+'" aria-pressed="'+(mode===m)+'">'+m+'</button>').join('')+'</div><label>Outcome <select id="branch">'+alternatives.map((n,i)=>'<option value="'+i+'" '+(branch===i?'selected':'')+'>'+n+'</option>').join('')+'</select></label></div><div class="reel"><div class="story"><div class="eyebrow">Step '+(index+1)+' / 7 · '+project[[0,0,1,1,1,2,0][index]]+(branch?' · Simulated':' · Routed')+'</div><h2 id="movietitle">'+title+'</h2><p>'+description+'</p>'+(quiz?'<div class="choices">'+choices+'</div><div role="status" class="'+(solved?'ok':'warn')+'">'+(answer===-1?'Choose a response.':solved?'Correct. '+outcome:'Try again. '+['Check the three client balances.','Compare 48 with 51.','Preserve the proven backup.','Check for forward progress.','A missing reply can hide a real commit.','Do not change the official book.','Check the mirror, head and event identity.'][index])+'</div>':'')+'</div><div class="exhibit">'+drawing+(quiz&&!solved?'':verdict(outcome,final?'Recorded final decision':'Recorded run · '+alternatives[branch]))+'</div></div><div class="filmfoot"><a href="incident-'+branch+'.json" class="textlink" target="_blank" rel="noopener">Run JSON</a><div class="actions">'+button('back','Back',index===0,false)+(!quiz?button('auto',playing?'Pause':final?'Replay':'Play',false,false):'')+button('next',final?'Finish':'Next',quiz&&!solved)+'</div></div>'
 $('#close').onclick=()=>film.close()
 $('#branch').onchange=e=>{stop();branch=+e.target.value;answer=-1;replayFrame();$('#branch').focus()}
 all('[data-mode]').forEach(b=>b.onclick=()=>{stop();mode=b.dataset.mode;answer=-1;replayFrame()})
 all('[data-frame]').forEach(b=>b.onclick=()=>go(+b.dataset.frame))
 all('[data-answer]').forEach(b=>b.onclick=()=>{answer=+b.dataset.answer;replayFrame();$(solved||answer===correct?'#next':'[data-answer="'+answer+'"]').focus({preventScroll:true})})
 $('#back').onclick=()=>go(index-1)
 $('#next').onclick=()=>final?film.close():go(index+1)
 if(!quiz)$('#auto').onclick=()=>{if(final){index=0;playing=true}else playing=!playing;replayFrame()}
 if(playing)tick=setTimeout(()=>{index++;if(index>=6)stop();replayFrame()},7600)
}
function go(i){stop();answer=-1;index=i;replayFrame()}
async function openFilm(quiz){
 film.showModal();movie.innerHTML='<p class="story">Opening the recorded run…</p>'
 try{
 const json=async file=>{const r=await fetch(file);if(!r.ok)throw Error(file);return r.json()}
 records??=await Promise.all([0,1,2,3].map(async i=>{
   const [story,metrics]=await Promise.all([json('incident-'+i+'.json'),json('metrics'+(i?'-'+i:'')+'.json')])
   if(story.profile!==metrics.profile)throw Error('Profile mismatch')
   return {...story,metrics}
 }))
 if(!film.open)return
 index=0;branch=0;mode=quiz?'investigate':'watch';answer=-1;playing=!quiz&&!matchMedia('(prefers-reduced-motion: reduce)').matches;replayFrame();$('#close').focus()
 }catch{movie.innerHTML='<div class="story">The recorded files could not load. Check your connection and retry. <button id="close">Close</button></div>';$('#close').onclick=()=>film.close()}
}
film.onclose=stop
all('[data-film]').forEach(b=>b.onclick=e=>{e.preventDefault();openFilm(false)})
$('[data-investigate]').onclick=()=>openFilm(true)
if(location.hash==='#watch'||location.hash==='#investigate')openFilm(location.hash==='#investigate')
