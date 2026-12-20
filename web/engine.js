// Browser model of the S1 / E1 FUND fixture. The original programs live in the source repository.
export const events = {16:[0,1,5],17:[1,2,3],18:[2,0,3],19:[1,0,3]}
export function book(seq){
 const a=[50,30,20]
 for(let n=16;n<=seq;n++){const [from,to,qty]=events[n];a[from]-=qty;a[to]+=qty}
 return a
}
export function reconcile(step,qty){
 const cut=step<2?18:19, applied=step<3?18:19, official=book(cut), mirror=step===0?[54,29,17]:book(applied)
 const delta=mirror.map((n,i)=>n-official[i])
 const outcome=cut!==applied?'PENDING_SYNC':delta.some(Boolean)?'HOLD_RECONCILIATION':qty>official[0]?'HOLD_INSUFFICIENT':'ELIGIBLE'
 return {official,mirror,delta,cut,applied,outcome}
}
export function route({standby,quorum,clean,rollback,changed,stalls}){
 if(changed && (!standby||!quorum||!clean||stalls>=3))return ['ROLLBACK','Restore R2 and verify a fresh commit before resuming writes.']
 if(!standby)return ['DEFER','The standby failed the two-way canary. Leave R2 in service.']
 if(!quorum)return ['DEFER','A 2–2 split cannot commit. A working HTTP endpoint alone is insufficient.']
 if(!clean)return ['DEFER','Clear the outstanding instruction by ID before changing the path.']
 if(!rollback)return ['DEFER','Rehearse a return to R2 before taking it out of service.']
 if(changed)return stalls?['WATCH','HTTP is up but commits have stopped. Three consecutive stalls trigger rollback.']:['VERIFIED','R3 carries both directions and a fresh write has committed.']
 return ['APPROVE','The standby passed in both directions. Three fresh probes committed and the pending queue is empty.']
}
export const patterns={
 missing:['Last event lost',[16,17,18],19],
 burst:['Burst loss',[16,19],19],
 reorder:['Out of order',[16,18,17,19],19],
 duplicate:['Duplicate copies',[16,16,17,18,19,19],19],
 unavailable:['Replay unavailable',[16,17,18],19],
 conflict:['Conflicting copy',[16,17,18,19,-19],19],
 unknown:['Unknown head',[16,17,18,19],null]
}
export function receive(key,n,recover=false){
 const [,arrival,head]=patterns[key], seen=new Set(),log=[]
 let cursor=15,duplicates=0,conflict=false
 function apply(seq,source){
   if(seq<0){conflict=true;log.push('Conflicting EV19 · freeze the trusted view');return}
   if(seen.has(seq)){duplicates++;log.push('EV'+seq+' · duplicate ignored');return}
   const prev=cursor
   seen.add(seq)
   while(seen.has(cursor+1))cursor++
   log.push(source+' '+seq+' · '+(prev===cursor?'buffered':'released through '+cursor))
 }
 arrival.slice(0,n).forEach(seq=>apply(seq,'Feed'))
 function gap(){
  let end=cursor
  while(end<(head||Math.max(cursor,...seen))&&!seen.has(end+1))end++
  return end===cursor?[]:[cursor+1,end]
 }
 const range=gap()
 if(recover&&range.length){
  if(key==='unavailable')log.push('Two attempts exhausted · replay unavailable')
  else{
   for(let s=range[0];s<=range[1];s++)apply(s,'Replay')
   if(key==='missing')apply(19,'Late copy')
  }
 }
 const state=conflict?'CONFLICT':!head?'HEAD_UNKNOWN':cursor===head?'CURRENT_THROUGH(19)':recover?'INCOMPLETE':'GAPPED'
 return {cursor,duplicates,seen,log,range:gap(),state,held:book(conflict?18:cursor)}
}
