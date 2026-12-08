import http from 'k6/http';
import { check, fail } from 'k6';
import exec from 'k6/execution';
import { Trend, Counter } from 'k6/metrics';
const fixtures = JSON.parse(open(__ENV.FIXTURES));
if (fixtures.baseUrl !== 'https://localhost:5091') throw new Error('Only the isolated Lab6 origin is allowed');
const base = fixtures.baseUrl;
const mode = __ENV.PROFILE || 'catalog';
const duration = new Trend('nfr_duration', true);
const final = new Trend('diagnostic_final', true);
const completed = new Counter('diagnostics_completed');
const errors = new Counter('nfr_errors');
const answers = new Counter('diagnostic_answers');
const thresholds = {checks:['rate==1'], nfr_errors:['count==0']};
let scenarios;
if(mode === 'catalog') {
  scenarios = {};
  ['teachers','courses','schedule'].forEach((route,i) => {
    scenarios[route] = {executor:'constant-arrival-rate',rate:50,timeUnit:'1s',duration:'20s',preAllocatedVUs:60,maxVUs:60,startTime:`${2+i*23}s`,gracefulStop:'5s',exec:'catalog',env:{ROUTE:route}};
    thresholds[`nfr_duration{route:${route}}`] = ['p(95)<=500'];
  });
  thresholds.dropped_iterations=['count==0'];
} else if(mode === 'exit') {
  scenarios={exit:{executor:'per-vu-iterations',vus:30,iterations:1,maxDuration:'2m',exec:'diagnostic'}};
  thresholds.diagnostic_final=['max<=1500'];
  thresholds.diagnostics_completed=['count==30'];
} else if(mode === 'daily') {
  scenarios={daily:{executor:'per-vu-iterations',vus:30,iterations:1,maxDuration:'1m',exec:'daily'}};
  thresholds.nfr_duration=['max<=1500'];
} else {
  const n=mode==='high'?200:1;
  scenarios={diagnostic:{executor:'per-vu-iterations',vus:n,iterations:mode==='high'?1:20,maxDuration:'3m',exec:'diagnostic'}};
  thresholds.diagnostic_final=['max<=1500'];
  thresholds.diagnostics_completed=[`count==${mode==='high'?200:20}`];
}
export const options = {scenarios, thresholds, summaryTrendStats:['min','med','p(90)','p(95)','p(99)','max','count'], discardResponseBodies:false, tlsVersion:{min:'tls1.2',max:'tls1.3'}};
function params(user, name) {return {headers:{Authorization:`Bearer ${user.token}`,'Content-Type':'application/json',Origin:base},tags:{name},timeout:'30s'};}
function json(response, name) {
  const ok=check(response,{[`${name}: HTTP 200`]:r=>r.status===200});
  if(!ok) {errors.add(1); fail(`${name} HTTP ${response.status}`);}
  return response.json();
}
export function setup() {
  // Warm compilation/query plans outside measured requests. No checks or errors suppressed.
  const user=fixtures.catalog[0];
  for(let i=0;i<3;i++) for(const route of ['/api/teachers','/api/courses',`/api/learning/students/${user.id}`]) {
    if(http.get(base+route,params(user,'warmup')).status!==200) throw new Error('Warm-up failed');
  }
}
export function catalog() {
  errors.add(0);
  const user=fixtures.catalog[exec.scenario.iterationInTest % fixtures.catalog.length];
  const route=__ENV.ROUTE;
  const path=route==='schedule'?`/api/learning/students/${user.id}`:`/api/${route}`;
  const response=http.get(base+path,params(user,route));
  duration.add(response.timings.duration,{route});
  const data=json(response,route);
  check(data,{[`${route}: meaningful payload`]:d=>route==='schedule'?d.lessons?.length===8:Array.isArray(d)&&d.length>0}) || errors.add(1);
}
export function diagnostic() {
  errors.add(0);
  const user=mode==='exit'?fixtures.exit[exec.vu.idInTest-1]:mode==='high'?fixtures.high[exec.vu.idInTest-1]:fixtures.low[exec.scenario.iterationInTest];
  let test=json(http.post(base+(mode==='exit'?'/api/school/modules/'+fixtures.exitModuleId+'/exit':'/api/student/tests'),JSON.stringify({context:'starter'}),params(user,'start')),'start');
  let count=0;
  while(test.status==='InProgress' && count<20) {
    const q=test.question;
    const requestId=`${fixtures.run.slice(3).padEnd(8,'0').slice(0,8)}-0000-4000-8000-${(exec.vu.idInTest*100000+exec.scenario.iterationInTest*100+count).toString(16).padStart(12,'0')}`;
    const response=http.post(base+`/api/student/tests/${test.id}/answers`,JSON.stringify({questionId:q.id,answer:fixtures.answers[q.id],requestId,version:test.version}),params(user,'answer'));
    test=json(response,'answer'); count++; answers.add(1);
    duration.add(response.timings.duration);
    if(test.status==='Completed') final.add(response.timings.duration);
  }
  if(check(test,{'diagnostic completed with result':t=>t.status==='Completed'&&Number.isInteger(t.result?.mathScore)})) completed.add(1); else errors.add(1);
}
export function daily() {
  errors.add(0);
  const user=fixtures.daily[exec.vu.idInTest-1];
  const task=json(http.get(base+'/api/portal/daily',params(user,'daily get')),'daily get');
  const response=http.post(base+'/api/portal/daily',JSON.stringify({answer:task.options[1]}),params(user,'daily result'));
  duration.add(response.timings.duration);
  const result=json(response,'daily result');
  check(result,{'daily result saved and correct':d=>d.completed&&d.correct}) || errors.add(1);
}
export function handleSummary(data) {
  return {[__ENV.RESULT]:JSON.stringify({profile:mode,checkedAt:new Date().toISOString(),tool:'k6',metrics:data.metrics,root_group:data.root_group,options:data.options},null,2)};
}
