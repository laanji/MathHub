"""Bounded load test; only https://localhost:5091 and mathhub_lab6_* are accepted."""
import time,json,concurrent.futures,threading,os,ctypes,statistics,math
from datetime import datetime,timezone
from collections import Counter
from lab6_support import Client,role_client,LOCAL,sql
from test_transactions import seed
def percentile(values,p):
 a=sorted(values);return round(a[max(0,math.ceil(len(a)*p)-1)],2) if a else None
def summary(values):return {'count':len(values),'minMs':round(min(values),2),'medianMs':round(statistics.median(values),2),'p95Ms':percentile(values,.95),'p99Ms':percentile(values,.99),'maxMs':round(max(values),2)}
class MemoryCounters(ctypes.Structure):
 _fields_=[('cb',ctypes.c_ulong),('PageFaultCount',ctypes.c_ulong),('PeakWorkingSetSize',ctypes.c_size_t),('WorkingSetSize',ctypes.c_size_t),('QuotaPeakPagedPoolUsage',ctypes.c_size_t),('QuotaPagedPoolUsage',ctypes.c_size_t),('QuotaPeakNonPagedPoolUsage',ctypes.c_size_t),('QuotaNonPagedPoolUsage',ctypes.c_size_t),('PagefileUsage',ctypes.c_size_t),('PeakPagefileUsage',ctypes.c_size_t)]
def resource_sample(pid):
 kernel=ctypes.WinDLL('kernel32',use_last_error=True);psapi=ctypes.WinDLL('psapi',use_last_error=True)
 kernel.OpenProcess.restype=ctypes.c_void_p;kernel.OpenProcess.argtypes=[ctypes.c_ulong,ctypes.c_int,ctypes.c_ulong]
 kernel.CloseHandle.argtypes=[ctypes.c_void_p];psapi.GetProcessMemoryInfo.argtypes=[ctypes.c_void_p,ctypes.POINTER(MemoryCounters),ctypes.c_ulong]
 process=kernel.OpenProcess(0x410,False,pid)
 if not process:raise OSError('Cannot read API process metrics')
 try:
  counters=MemoryCounters();counters.cb=ctypes.sizeof(counters)
  if not psapi.GetProcessMemoryInfo(process,ctypes.byref(counters),counters.cb):raise OSError('Cannot sample memory')
  times=[ctypes.c_ulonglong() for _ in range(4)]
  kernel.GetProcessTimes.argtypes=[ctypes.c_void_p]+[ctypes.POINTER(ctypes.c_ulonglong)]*4
  if not kernel.GetProcessTimes(process,*[ctypes.byref(v) for v in times]):raise OSError('Cannot sample CPU')
  return {'at':time.perf_counter(),'workingSetMiB':round(counters.WorkingSetSize/1048576,2),'privateMiB':round(counters.PagefileUsage/1048576,2),'cpuSeconds':(times[2].value+times[3].value)/10_000_000}
 finally:kernel.CloseHandle(process)
server=json.loads((LOCAL/'release-server.json').read_text(encoding='utf-8-sig'));assert server['build']=='Release' and not server['instrumented'];pid=server['processId']
admin=role_client('admin');code,bank,_=admin.request('/api/admin/questions');assert code==200
answers={q['id']:q['correctAnswer'] for q in bank}
cohort='load'+datetime.now(timezone.utc).strftime('%H%M%S')
users=seed(cohort,200)
(LOCAL/'load-fixtures.json').write_text(json.dumps(users),encoding='utf-8')
samples=[];stop=threading.Event()
def monitor():
 while not stop.is_set():
  samples.append(resource_sample(pid));stop.wait(.5)
monitor_thread=threading.Thread(target=monitor,daemon=True);monitor_thread.start()
start=time.perf_counter();barrier=threading.Barrier(200)
def diagnostic(user):
 c=Client(user['token']);latencies=[];last_ms=None;barrier.wait(timeout=30)
 at=time.perf_counter();code,test,_=c.request('/api/student/tests','POST',{'context':'starter'});latencies.append((time.perf_counter()-at)*1000)
 if code!=200:return {'ok':False,'status':code,'stage':'start','latencies':latencies}
 import uuid
 count=0
 while test['status']=='InProgress' and count<20:
  q=test['question'];at=time.perf_counter();code,test,_=c.request('/api/student/tests/'+test['id']+'/answers','POST',{'questionId':q['id'],'answer':answers[q['id']],'requestId':str(uuid.uuid4()),'version':test['version']});elapsed=(time.perf_counter()-at)*1000;latencies.append(elapsed);count+=1
  if code!=200:return {'ok':False,'status':code,'stage':'answer','latencies':latencies}
  if test['status']=='Completed':last_ms=elapsed
 return {'ok':test['status']=='Completed','answers':count,'score':test.get('score'),'finalMs':last_ms,'latencies':latencies}
try:
 with concurrent.futures.ThreadPoolExecutor(max_workers=200) as pool:diagnostics=list(pool.map(diagnostic,users))
 elapsed=time.perf_counter()-start
 print('Completed diagnostic sessions:',sum(x['ok'] for x in diagnostics),'/200',flush=True)
 diagnostic_result={'sessions':200,'completed':sum(x['ok'] for x in diagnostics),'durationSeconds':round(elapsed,2),'requestLatency':summary([v for x in diagnostics for v in x['latencies']]),'finalAnswerLatency':summary([x['finalMs'] for x in diagnostics if x.get('finalMs') is not None]),'answers':sum(x.get('answers',0) for x in diagnostics),'errors':[{'status':x.get('status'),'stage':x.get('stage')} for x in diagnostics if not x['ok']]}
 # Open-loop GET workload, 50 scheduled arrivals per second, 20 seconds.
 clients=[Client(x['token']) for x in users[:10]]
 for c in clients:c.request('/api/portal/students/'+users[clients.index(c)]['id']+'/progress')
 get_start=time.perf_counter();get_results=[]
 def get(index,scheduled):
  at=time.perf_counter();uid=users[index%10]['id'];code,_,_=clients[index%10].request('/api/portal/students/'+uid+'/progress');end=time.perf_counter()
  return {'status':code,'latencyMs':(end-at)*1000,'arrivalToEndMs':(end-scheduled)*1000}
 with concurrent.futures.ThreadPoolExecutor(max_workers=32) as pool:
  pending=[]
  for i in range(1000):
   scheduled=get_start+i/50;delay=scheduled-time.perf_counter()
   if delay>0:time.sleep(delay)
   pending.append(pool.submit(get,i,scheduled))
  get_results=[p.result() for p in pending]
 get_elapsed=time.perf_counter()-get_start
 print('GET at 50 req/s:',dict(Counter(x['status'] for x in get_results)),flush=True)
 get_result={'targetRps':50,'scheduledSeconds':20,'requests':1000,'durationSeconds':round(get_elapsed,2),'actualRps':round(1000/get_elapsed,2),'statuses':dict(Counter(x['status'] for x in get_results)),'latency':summary([x['latencyMs'] for x in get_results]),'arrivalToEnd':summary([x['arrivalToEndMs'] for x in get_results])}
finally:
 stop.set();monitor_thread.join(timeout=2);samples.append(resource_sample(pid))
cpu_elapsed=samples[-1]['at']-samples[0]['at'];cpu_seconds=samples[-1]['cpuSeconds']-samples[0]['cpuSeconds']
result={'checkedAt':datetime.now(timezone.utc).isoformat(),'environment':{'build':'Release','instrumented':False,'https':True,'database':'isolated PostgreSQL 16','sameMachineGenerator':True,'logicalProcessors':os.cpu_count()},'diagnostics':diagnostic_result,'get50rps':get_result,'resources':{'apiPid':pid,'samples':len(samples),'peakWorkingSetMiB':max(x['workingSetMiB'] for x in samples),'peakPrivateMiB':max(x['privateMiB'] for x in samples),'cpuSeconds':round(cpu_seconds,2),'meanCpuPercentOfMachine':round(cpu_seconds/cpu_elapsed/(os.cpu_count() or 1)*100,2)},'databaseCompleted':int(sql(f"SELECT count(*) FROM assessment.tests t JOIN identity.users u ON u.id=t.student_id WHERE u.email LIKE '{cohort}%@lab6.example.test' AND t.status='Completed';"))}
(LOCAL/'performance.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False,indent=2),flush=True)
assert diagnostic_result['completed']==200 and get_result['statuses'].get(200,0)==1000
