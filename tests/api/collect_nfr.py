"""Summarize measured NFR evidence without publishing private test credentials."""
from pathlib import Path
import json, hashlib, shutil, re
from datetime import datetime, timezone
from lab6_support import ROOT, LOCAL, sql

dest=ROOT/'docs/lab6/nfr';dest.mkdir(exist_ok=True)
load=lambda name:json.loads((LOCAL/(name+'.json')).read_text(encoding='utf-8-sig'))
data={name:load('k6-'+name) for name in ('catalog','low','high','daily','browser')}
metric=lambda profile,name:data[profile]['metrics'][name]['values']
catalog={route:metric('catalog','nfr_duration{route:'+route+'}') for route in ('teachers','courses','schedule')}
assert all(x['count']>=1000 and x['p(95)']<=500 for x in catalog.values())
assert metric('catalog','dropped_iterations')['count']==0
for profile in data:
    assert metric(profile,'checks')['rate']==1
for profile,expected in [('low',20),('high',200)]:
    assert metric(profile,'diagnostics_completed')['count']==expected
    assert metric(profile,'nfr_errors')['count']==0
    assert metric(profile,'diagnostic_final')['max']<=1500
assert metric('daily','nfr_duration')['count']==30
assert metric('daily','nfr_duration')['max']<=1500
assert metric('browser','account_fcp')['count']==10
assert metric('browser','account_fcp')['max']<=2000
assert metric('browser','account_failures')['count']==0
fixture=load('k6-fixtures'); run=fixture['run']
assert re.fullmatch(r'nfr[a-f0-9]{10}',run)
completed=int(sql(f"SELECT count(*) FROM assessment.tests t JOIN identity.users u ON u.id=t.student_id WHERE u.email LIKE '{run}high.%@lab6.example.test' AND t.status='Completed';"))
daily_count=int(sql(f"SELECT count(*) FROM gamification.daily_answers a JOIN identity.users u ON u.id=a.student_id WHERE u.email LIKE '{run}daily.%@lab6.example.test';"))
assert completed==200 and daily_count==30
before_path=LOCAL/'k6-catalog-generator-before.json'
if not before_path.exists(): before_path=dest/'catalog-generator-before.json'
before=json.loads(before_path.read_text(encoding='utf-8-sig')) if before_path.exists() else None
environment=load('nfr-environment')
environment['toolVersion']=(LOCAL/'k6-version.txt').read_text(encoding='utf-8-sig').strip()
environment['buildAssets']={p.relative_to(ROOT).as_posix():{'bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()} for folder in ('src/MathHub.Web/dist/assets','src/MathHub.Web/public/fonts') for p in (ROOT/folder).glob('*') if p.is_file()}
environment['browser']='Microsoft Edge Chromium; exact version recorded by browser-version.txt'
environment['browserVersion']=(LOCAL/'browser-version.txt').read_text(encoding='utf-8-sig').strip() if (LOCAL/'browser-version.txt').exists() else None
result={'checkedAt':datetime.now(timezone.utc).isoformat(),'productionCodeBase':'c51bb5db1d68adb7b0a7e8715aad1ad363ef9ed3','scope':'Added acceptance/performance measurement only; no production code changes in this revision. Historical results remain in parent docs/lab6 files.','catalog':catalog,'catalogDroppedIterations':metric('catalog','dropped_iterations')['count'],'diagnostics':{'lowSessions':20,'lowConcurrentVUs':1,'highSessions':200,'highConcurrentVUs':200,'lowFinal':metric('low','diagnostic_final'),'highFinal':metric('high','diagnostic_final'),'lowAnswers':metric('low','nfr_duration'),'highAnswers':metric('high','nfr_duration'),'databaseCompleted':completed,'finalP95GrowthRatio':metric('high','diagnostic_final')['p(95)']/metric('low','diagnostic_final')['p(95)']},'daily':metric('daily','nfr_duration'),'dailyDatabaseResults':daily_count,'browser':{'fcp':metric('browser','account_fcp'),'domGreetingReady':metric('browser','account_ready'),'network':data['browser']['network'],'samples':10,'note':'DOM greeting readiness is not Time to Interactive. FCP is captured separately after a real paint entry exists.'},'initialGeneratorRun':{'droppedIterations':before['metrics']['dropped_iterations']['values']['count'] if before else None,'measuredRequests':before['metrics']['nfr_duration']['values']['count'] if before else None,'nfrErrors':before['metrics']['nfr_errors']['values']['count'] if before else None,'correction':'Warm-up outside measured phase; preallocate 60 VUs; repeat without dropped iterations. This is a generator-method correction, not an application defect.'},'interpretation':{'NFR-01':'Confirmed locally on all three specified routes with k6 at 50 arrivals/s each.','NFR-02':'Confirmed for implemented entry and daily tests; Exit test absent and outside this revision.','NFR-03':'FCP confirmed in 10 cold-cache authenticated Chromium samples at 10 Mbps/20 ms. Other browser/TTI claims are not made.','NFR-06':'200/200 concurrent diagnostics complete with no HTTP failures and max final response <=1500 ms. Literal no-latency-degradation claim is NOT established: latency grows versus low-load baseline. Baseline and load use same source/build/environment.'}}
for name,content in data.items():
    (dest/(name+'.json')).write_text(json.dumps(content,ensure_ascii=False,indent=2),encoding='utf-8')
(dest/'environment.json').write_text(json.dumps(environment,ensure_ascii=False,indent=2),encoding='utf-8')
(dest/'summary.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
if before_path.exists() and before_path.resolve()!=(dest/'catalog-generator-before.json').resolve():
    shutil.copyfile(before_path,dest/'catalog-generator-before.json')
shutil.copyfile(LOCAL/'nfr-account.png',dest/'account-fcp.png')
print(json.dumps(result,ensure_ascii=False,indent=2))
