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
// Small wireframe marks echo the changing 3D shapes, including in fallback mode.
all('.pin i').forEach((el,i)=>{
 const lines=Array.from({length:i===1?8:9},(_,j)=>{
  if(!i)return '<ellipse cx="24" cy="'+(11+j*3.25)+'" rx="20" ry="8"/>'
  if(i===1)return '<rect x="10" y="10" width="28" height="28" transform="rotate('+j*11.25+' 24 24)"/>'
  return '<ellipse cx="24" cy="24" rx="22" ry="9" transform="rotate('+(-60+15*j)+' 24 24)"/>'
 })
 el.innerHTML='<svg aria-hidden="true" viewBox="0 0 48 48" fill="none" stroke="'+['#9ce2d5','#bbb3ff','#aebdfb'][i]+'" stroke-width=".85">'+lines.join('')+'</svg>'
})
$('.case').insertAdjacentHTML('beforeend','<svg aria-hidden="true" viewBox="0 0 800 620" fill="none"><defs><linearGradient id="halo" x2="0.32" y2="1"><stop stop-color="#74f8e7"/><stop offset=".53" stop-color="#8c9aef"/><stop offset="1" stop-color="#cbb5ff"/></linearGradient></defs><g stroke="url(#halo)" stroke-width=".96" opacity=".78">'+Array.from({length:75},(_,j)=>'<ellipse cx="440" cy="310" rx="'+(200+55*Math.cos(j*.098))+'" ry="'+(132+71*Math.sin(j*.098))+'" transform="rotate('+j*2.4+' 440 310)"/>').join('')+'</g></svg>')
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
 $('#switch').onclick=()=>{net.changed=!net.changed;net.stalls=0;network();$('#switch').focus({preventScroll:true})}
 if($('#stall'))$('#stall').onclick=()=>{net.stalls++;network();$(net.stalls===3?'#switch':'#stall').focus({preventScroll:true})}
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
 $('#recover').onclick=()=>{replayed=true;feed();$('#nextpkt').focus({preventScroll:true})}
}
reset()
function follow(){
 let i=slugs.indexOf(location.hash.slice(1))
 if(i>=0)change(i)
}
follow();window.onhashchange=follow
let guide3D=null,viewState=null
function fallback(){
 const image='<img class="fallback" alt="Gowtham, your guide" src="model.png">'
 $('#scene').innerHTML=image;$('#stage').innerHTML=image;$('#model').classList.add('flat')
 guide3D=null
}
window.addEventListener('labfallback',fallback,{once:true})
if(!new URLSearchParams(location.search).has('flat'))import('./scene.js').then(m=>m.drawLab(i=>i===3?openFilm(true):change(i))).then(g=>{guide3D=g;if(viewState)g.update(viewState)}).catch(fallback)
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
let narrated=false,speech=null,loadRequest=0
const canSpeak='speechSynthesis' in window&&'SpeechSynthesisUtterance' in window
function silence(){
 if(speech){speech=null;window.speechSynthesis.cancel()}
 if(viewState)viewState.speaking=false
}
function readAloud(words,done){
 silence()
 if(!narrated||!canSpeak)return
 const u=new SpeechSynthesisUtterance(words)
 const voices=speechSynthesis.getVoices().filter(v=>/^en/i.test(v.lang))
 const voice=voices.find(v=>/Ravi|Prabhat|David|Ryan|Daniel|Guy/.test(v.name))||voices.find(v=>v.lang==='en-IN')||voices.find(v=>v.default)
 if(voice)u.voice=voice
 u.lang=voice?.lang||'en-IN';u.rate=.98
 speech=u
 u.onstart=()=>{if(speech===u&&viewState)viewState.speaking=true}
 u.onend=u.onerror=e=>{
  if(speech!==u)return
  if(viewState)viewState.speaking=false
  speech=null
  if(e.type==='error'){narrated=false;$('#voice').textContent='Text only';$('#voice').setAttribute('aria-pressed','false')}
  if(done)done()
 }
 speechSynthesis.speak(u)
}
function present(feedback=false,correct=false){
 viewState={step:index,feedback,correct,speaking:false}
 guide3D?.update(viewState)
}
const alternatives=['Recovered','Replay offline','Conflict','No head']
const last=[
 ['One transfer. One credit.','I replay only event 19 and ignore its late duplicate. Both books now show 51, 29 and 20. When I check A’s request again, all 51 units are available.','Release 51','Repost TX19'],
 ['The gap stays open','Both replay attempts failed. The mirror is still at 18. An official balance of 51 alone cannot clear the request.','Assume delivery','Keep pending'],
 ['Two copies disagree','A competing payload claims EV19. The receiver reached 19, but the trusted mirror stays at 18. Freeze the decision for investigation.','Hold for conflict','Trust the latest'],
 ['No proof of completeness','Both books agree at 19. Without the authoritative head there is no proof that 19 is current. Wait for confirmation.','Release 51','Keep pending']
]
function frames(){
 const m=records[branch].metrics
 const profile=m.profile==='ROUTED_FIXTURE'?'Linux routing lab':'Portable simulation'
 return [
 ['Which book do we trust?','I’m Gowtham. Let’s start with a request for 51 units. Both books add up to 100. Look at client A. My register shows 48, but the copy shows 54.','Trust the total','Hold and compare',1],
 ['Three units short','I rebuilt the copy through event 18. Now both books show 48 for A. Fixing the record didn’t put three more units in the account.','Hold for funds','Release 51',0],
 ['Can we switch routes?','Before I take R2 offline, I send traffic both ways over R3. Three test writes succeed, the queue is empty and I can switch back if needed.','Withdraw R2','Remove both paths',0],
 ['Verify the new route',profile+' · R3 carries traffic both ways after '+m.verified_route_ms.toFixed(1)+' ms. Early reads missed '+m.early_reads_missed+' of '+m.early_reads_planned+'. A fresh commit verifies progress at '+m.first_verified_commit_ms.toFixed(1)+' ms.','Rely on HTTP alone','Verify a commit',1],
 ['Did it go through?','B sends three units to A. I lose the reply. A second transfer could pay A twice. When I look up the original ID, TX19, I see it already went through.','Look up TX19','Create a new ID',0],
 branch===3?['The head is absent','The mirror is at 18. EV19 can still arrive, but the independent head is unavailable. A quiet feed cannot prove the last sequence.','Wait for proof','Assume complete',0]:['Where’s event 19?','Both feeds went quiet at 18. I check the official sequence number separately. It says 19. That’s how I know the last event is missing, even if another one never arrives.','Post TX19 again','Replay [19, 19]',1],
 [...last[branch],branch%2]
 ]
}
function stop(){clearTimeout(tick);playing=false;silence()}
const feedbackText=[
 ['Exactly. Equal totals can hide errors in every account.','Look at A, B and C separately. The totals hide three differences.'],
 ['Right. A still needs three more units.','Compare the 48 available units with the 51 requested.'],
 ['Yes. We verified R3 and kept a way back to R2.','Keep a working route available during the change.'],
 ['Yes. Only a new commit shows that writes are working.','A server can answer while writes are stalled.'],
 ['Exactly. The original instruction ID tells us whether it was recorded.','A new ID could create a second payment.'],
 ['Right. We need independent proof of the latest event.', 'A quiet feed alone cannot prove that the copy is up to date.'],
 ['That matches the recorded decision.', 'Check the final balance, the latest sequence and whether the event has a conflict.']
]
function replayFrame(){
 clearTimeout(tick)
 const [title,description,one,two,correct]=frames()[index],quiz=mode==='investigate',solved=answer===correct
 const final=index===6, story=records[branch],dec=story.decisions[[0,1,1,1,2,2,3][index]]
 const outcome=index===2?'APPROVE':index===3?'VERIFIED':index===4?'COMMITTED':dec.outcome
 const drawing=index===2||index===3?topology(index===3,true,true):index===4?
 '<div class="receipt"><span>TX19 · B to A · 3 FUND</span><strong>Reply lost</strong><span>Lookup · '+story.instruction.lookup.state+'</span><span>Retry · Same EV19</span></div>':
 index===5||final?'<div class="metarow"><span>Head '+(story.head||'unknown')+'</span><span>Trusted mirror '+dec.applied+'</span></div>'+packets(new Set(),dec.applied,[],final&&branch===2)+'<div class="metarow"><span>A holds '+dec.held+'</span><span>Request 51</span></div>':table(reconcile(index,51))
 const reaction=answer===-1?'Choose a response.':feedbackText[index][solved?0:1]
 const choices=[one,two].map((txt,i)=>'<button class="'+(answer===i?(solved?'right':'wrong'):'')+'" data-answer="'+i+'">'+txt+'</button>').join('')
 movie.innerHTML='<div class="filmbar"><strong>Walk with <em>Gowtham</em></strong><div class="actions"><button id="voice" aria-pressed="'+narrated+'" title="Use the browser’s text-to-speech voice" '+(canSpeak?'':'disabled')+'>'+(canSpeak?(narrated?'Voice on':'Voice off'):'Text only')+'</button><button id="close" aria-label="Close incident">'+icon('close')+'</button></div></div><div class="progress">'+frames().map(([t],i)=>'<button title="'+t+'" aria-label="Step '+(i+1)+'" data-frame="'+i+'" class="'+(i<=index?'on':'')+'"></button>').join('')+'</div><div class="filmtools"><div class="switch">'+['watch','investigate'].map(m=>'<button data-mode="'+m+'" aria-pressed="'+(mode===m)+'">'+m+'</button>').join('')+'</div><label>Outcome <select id="branch">'+alternatives.map((n,i)=>'<option value="'+i+'" '+(branch===i?'selected':'')+'>'+n+'</option>').join('')+'</select></label></div><div class="reel"><div class="story"><div class="eyebrow">Step '+(index+1)+' / 7 · '+project[[0,0,1,1,1,2,0][index]]+(branch?' · Simulated':' · Routed')+'</div><h2 id="movietitle">'+title+'</h2><p>'+description+'</p>'+(quiz?'<div class="choices">'+choices+'</div><div role="status" class="'+(solved?'ok':'warn')+'">'+reaction+'</div>':'')+'</div><div class="exhibit">'+drawing+(quiz&&!solved?'':verdict(outcome,final?'Recorded final decision':'Recorded run · '+alternatives[branch]))+'</div></div><div class="filmfoot"><a href="incident-'+branch+'.json" class="textlink" target="_blank" rel="noopener">Run JSON</a><span class="caption"><a id="tryProject" href="#'+slugs[[0,0,1,1,1,2,0][index]]+'">Try '+project[[0,0,1,1,1,2,0][index]]+'</a></span><div class="actions">'+button('back','Back',index===0,false)+(!quiz?button('auto',playing?'Pause':final?'Replay':'Play',false,false):'')+button('next',final?'See results':'Next',quiz&&!solved)+'</div></div>'
 present(answer!==-1,solved)
 const speak=answer!==-1?reaction:description
 $('#voice').onclick=()=>{
    narrated=!narrated
    if(!narrated)silence()
    $('#voice').textContent=narrated?'Voice on':'Voice off'
    $('#voice').setAttribute('aria-pressed',narrated)
    if(narrated){clearTimeout(tick);narrate()}
    else schedule()
 }
 $('#close').onclick=()=>film.close()
 $('#tryProject').onclick=e=>{e.preventDefault();film.close();change([0,0,1,1,1,2,0][index])}
 $('#branch').onchange=e=>{stop();branch=+e.target.value;answer=-1;replayFrame();$('#branch').focus()}
 all('[data-mode]').forEach(b=>b.onclick=()=>{stop();mode=b.dataset.mode;answer=-1;replayFrame()})
 all('[data-frame]').forEach(b=>b.onclick=()=>go(+b.dataset.frame))
 all('[data-answer]').forEach(b=>b.onclick=()=>{answer=+b.dataset.answer;replayFrame();$(solved||answer===correct?'#next':'[data-answer="'+answer+'"]').focus({preventScroll:true})})
 $('#back').onclick=()=>go(index-1)
 $('#next').onclick=()=>final?finishTour():go(index+1)
 if(!quiz)$('#auto').onclick=()=>{
  if(playing){stop();replayFrame.paused=true}
  else{if(final)index=0;playing=true}
  replayFrame()
 }
 function advance(){
  if(!film.open||!playing)return
  film.scrollTop=0;index++;if(index>=6)stop();replayFrame()
 }
 function schedule(){
  clearTimeout(tick)
  if(playing)tick=setTimeout(advance,Math.max(9100,description.split(' ').length*390))
 }
 function narrate(){
  if(playing)tick=setTimeout(advance,32000)
  readAloud(speak,()=>{if(playing){clearTimeout(tick);tick=setTimeout(advance,1450)}})
 }
 if(narrated&&!replayFrame.paused)narrate()
 else schedule()
 replayFrame.paused=false
}
function finishTour(){
 stop()
 const s=records[branch],d=s.decisions.at(-1)
 const words=[
  'We found event 19 and credited the transfer once. The next question I tested was how much traffic the receiver could recover during a burst of lost updates.',
  'We kept the request pending. Even a confirmed balance can’t replace a missing event in the copy.',
  'We stopped on conflicting evidence. I kept both versions of the event in the trace so you can see exactly where they disagree.',
  'We waited for confirmation. If we can’t prove we have the latest sequence, matching balances alone aren’t enough.'
 ][branch]
 const repo='https://github.com/EngineeredByTop-G/bank-infrastructure-lab'
 const linked='https://www.linkedin.com/in/gowtham-gowdan22/'
 movie.innerHTML='<div class="filmbar"><strong>Walk with <em>Gowtham</em></strong><button id="close" aria-label="Close results">'+icon('close')+'</button></div>'+
 '<div class="progress"><span class="finished"></span></div><div class="filmtools"><span>Incident review</span><a class="textlink" target="_blank" rel="noopener" href="incident-'+branch+'.json">Run JSON</a></div>'+
 '<div class="reel finale"><div class="story"><div class="eyebrow">'+d.outcome.replaceAll('_',' ')+'</div><h2 id="movietitle">What we <em>proved</em></h2><p>'+words+'</p><div class="actions"><button id="results" class="primary">Explore the evidence</button></div></div>'+
 '<div class="exhibit"><div class="fig"><strong>53</strong> release checks passed</div><div class="fig"><strong>108</strong> UDP trials</div><div class="fig"><strong>4</strong> recorded outcomes</div></div></div>'+
 '<div class="filmfoot"><button id="back">Back</button><div class="actions"><a href="'+repo+'">'+icon('github')+'GitHub</a><a href="'+linked+'">'+icon('linkedin')+'LinkedIn</a></div></div>'
 film.scrollTop=0
 $('#close').onclick=()=>film.close()
 $('#back').onclick=()=>{stop();replayFrame()}
 $('#results').onclick=()=>{
  film.close();history.replaceState(null,'','#evidence');$('#evidence').scrollIntoView()
 }
 viewState={step:7,speaking:false,feedback:true,correct:true}
 guide3D?.update(viewState)
 $('#close').focus({preventScroll:true})
 if(narrated)readAloud(words)
}
function go(i){stop();answer=-1;index=i;replayFrame();film.scrollTop=0}
async function openFilm(quiz){
 const id=++loadRequest;film.showModal();movie.innerHTML='<p class="story">Opening the recorded run…</p>'
 try{
 const json=async file=>{const r=await fetch(file);if(!r.ok)throw Error(file);return r.json()}
 records??=await Promise.all([0,1,2,3].map(async i=>{
   const [story,metrics]=await Promise.all([json('incident-'+i+'.json'),json('metrics'+(i?'-'+i:'')+'.json')])
   if(story.profile!==metrics.profile)throw Error('Profile mismatch')
   return {...story,metrics}
 }))
 if(!film.open||id!==loadRequest)return
 index=0;branch=0;mode=quiz?'investigate':'watch';answer=-1;playing=!quiz&&!matchMedia('(prefers-reduced-motion: reduce)').matches;replayFrame();$('#close').focus()
 }catch{movie.innerHTML='<div class="story">The recorded files could not load. Check your connection and retry. <button id="close">Close</button></div>';$('#close').onclick=()=>film.close()}
}
film.onclose=()=>{loadRequest++;stop();viewState=null;guide3D?.update(null);movie.replaceChildren()}
document.addEventListener('visibilitychange',()=>{if(document.hidden&&film.open&&playing)$('#auto')?.click()})
all('[data-film]').forEach(b=>b.onclick=e=>{e.preventDefault();openFilm(false)})
$('[data-investigate]').onclick=()=>openFilm(true)
if(location.hash==='#watch'||location.hash==='#investigate')openFilm(location.hash==='#investigate')
