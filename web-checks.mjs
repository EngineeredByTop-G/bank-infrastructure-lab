import {test} from 'node:test'
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import {reconcile,route,receive,patterns} from './web/engine.js'

const read=file=>readFileSync(new URL(file,import.meta.url),'utf8')
for(const [i,ending] of ['ELIGIBLE','PENDING_SYNC','HOLD_CONFLICT','PENDING_SYNC'].entries()){
 test('Recorded case '+i+' ends with '+ending,()=>{
   const text=read('web/incident-'+i+'.json')
   const run=JSON.parse(text)
   const prefix='evidence/examples/'+run.run_id+'/'
   assert.equal(text,read(prefix+'story.json'))
   const metrics=read('web/metrics'+(i?'-'+i:'')+'.json')
   assert.equal(metrics,read(prefix+'metrics.json'))
   assert.equal(JSON.parse(metrics).profile,run.profile)
   assert.equal(run.decisions.at(-1).outcome,ending)
   assert.equal(run.instruction.lookup.digest,run.instruction.retry.digest)
   assert.equal(run.instruction.actual.seq,19)
 })
}
test('Register decisions match all four snapshots in the routed fixture',()=>{
 const {decisions}=JSON.parse(read('web/incident-0.json'))
 for(const [i,d] of decisions.entries()){
  const s=reconcile(i,d.requested)
  assert.equal(s.cut,d.cut)
  assert.equal(s.applied,d.applied)
  assert.equal(s.official[0],d.held)
  assert.equal(s.outcome,d.outcome)
  if(d.rows.length)assert.deepEqual(s.delta,d.rows.map(r=>r.delta))
 }
 assert.equal(reconcile(1,48).outcome,'ELIGIBLE')
 assert.equal(reconcile(3,52).outcome,'HOLD_INSUFFICIENT')
})
test('Change Lab defers unsafe changes and rolls back on the third stall',()=>{
 const safe={standby:true,quorum:true,clean:true,rollback:true}
 assert.equal(route(safe)[0],'APPROVE')
 for(const key of Object.keys(safe))assert.equal(route({...safe,[key]:false})[0],'DEFER')
 for(const [stalls,status] of ['VERIFIED','WATCH','WATCH','ROLLBACK'].entries()){
  assert.equal(route({...safe,changed:true,stalls})[0],status)
 }
})
test('Feed Recovery handles seven delivery conditions',()=>{
 const run=(name,recover=false)=>receive(name,patterns[name][1].length,recover)
 assert.deepEqual(run('burst').range,[17,18])
 assert.deepEqual(run('missing').range,[19,19])
 for(const name of ['burst','missing','reorder','duplicate'])assert.deepEqual(run(name,true).held,[51,29,20])
 assert.equal(run('missing',true).duplicates,1)
 assert.equal(run('unavailable',true).state,'INCOMPLETE')
 assert.deepEqual(run('conflict').held,[48,32,20])
 assert.equal(run('unknown').state,'HEAD_UNKNOWN')
})
test('All UDP trial rows and the burst-loss comparison are reproducible',()=>{
 const csv=read('web/trials.csv')
 assert.equal(csv,read('evidence/examples/20261220T212345902-ea236cf9/results.csv'))
 const rows=csv.trim().split(/\r?\n/).slice(1).map(r=>r.split(','))
 assert.equal(rows.length,108)
 for(const [mode,expected] of [['dual',747],['replay',15000]]){
  const trials=rows.filter(([,rate,m,loss,limit])=>rate==='5000'&&m===mode&&loss==='burst'&&limit==='6000')
  assert.equal(trials.length,3)
  assert.equal(trials.reduce((n,r)=>n+ +r[7],0),expected)
 }
})
