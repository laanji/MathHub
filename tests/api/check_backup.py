"""Backup/restore round trip, restricted to the isolated Lab6 database."""
import json,os,subprocess,time,uuid
from datetime import datetime,timezone
from lab6_support import ROOT,LOCAL,RUNTIME,sql
cfg=json.loads((ROOT/'.local/appsettings.local.json').read_text(encoding='utf-8-sig'))
bin=ROOT/'.local/postgresql/pgsql/bin'
env={**os.environ,'PGPASSWORD':cfg['Development']['BootstrapPassword'],'PGCLIENTENCODING':'UTF8'}
database=RUNTIME['database'];assert database.startswith('mathhub_lab6_') and database!='mathhub'
restored='mathhub_lab6_restore_'+uuid.uuid4().hex[:8]
dump=LOCAL/'roundtrip.dump'
def run(program,*args):
 p=subprocess.run([str(bin/(program+'.exe')),'-h','127.0.0.1','-p','55432','-U','postgres',*args],env=env,capture_output=True,text=True,encoding='utf-8')
 if p.returncode:raise RuntimeError(program+' failed: '+p.stderr[:250])
 return p.stdout.strip()
tables=[x.split('|') for x in sql("SELECT schemaname,tablename FROM pg_tables WHERE schemaname IN ('identity','assessment','groups','learning','billing','gamification','notifications','support','audit','platform') ORDER BY 1,2;").splitlines()]
def counts(db):
 return {schema+'.'+table:int(run('psql','-X','-q','-A','-t','-d',db,'-v','ON_ERROR_STOP=1','-c',f'SELECT count(*) FROM "{schema}"."{table}";')) for schema,table in tables}
before=counts(database);assert 'platform.school_settings' in before;at=time.perf_counter()
run('pg_dump','-d',database,'-Fc','-f',str(dump));dump_s=time.perf_counter()-at
at=time.perf_counter();run('createdb','-O','mathhub',restored);run('pg_restore','-d',restored,'--exit-on-error',str(dump));restore_s=time.perf_counter()-at
after=counts(restored)
result={'checkedAt':datetime.now(timezone.utc).isoformat(),'tables':len(tables),'countsMatch':before==after,'rowCounts':before,'dumpBytes':dump.stat().st_size,'dumpSeconds':round(dump_s,2),'restoreSeconds':round(restore_s,2),'scope':'Local isolated PostgreSQL, manual pg_dump/pg_restore round trip; not a monthly RPO/RTO guarantee.'}
(LOCAL/'backup.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False,indent=2));assert before==after and len(tables)>0
