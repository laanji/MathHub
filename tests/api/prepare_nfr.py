"""Prepare private k6 fixtures only in the guarded Lab6 database."""
import json, uuid, hashlib, base64, hmac, time
from datetime import datetime, timezone
from lab6_support import ROOT, LOCAL, RUNTIME, sql, role_client

def seed(kind, count, score=None):
    """Batch synthetic fixture SQL; signing stays confined to Lab6 runtime keys."""
    data=[]; statements=[]
    for i in range(count):
        uid=str(uuid.uuid4()); sid=str(uuid.uuid4()); email=f'{kind}.{i}@lab6.example.test'
        statements.append(f"INSERT INTO identity.users(id,email,display_name,password_hash,role,email_confirmed,extended_group_consent,balance,birth_date,is_active,failed_logins,math_score) SELECT '{uid}','{email}','Перевірка Олексій',(SELECT password_hash FROM identity.users WHERE role='Administrator' LIMIT 1),'Student',true,false,0,'2000-01-01',true,0,{'NULL' if score is None else score};")
        statements.append(f"INSERT INTO identity.auth_sessions(id,user_id,expires_at,revoked) VALUES ('{sid}','{uid}',now()+interval '1 hour',false);")
        enc=lambda value:base64.urlsafe_b64encode(json.dumps(value,separators=(',',':')).encode()).rstrip(b'=')
        header=enc({'alg':'HS256','typ':'JWT'});body=enc({'sub':uid,'sid':sid,'role':'Student','iss':'MathHub','aud':'MathHub.Web','iat':int(time.time()),'exp':int(time.time())+3600})
        signature=base64.urlsafe_b64encode(hmac.new(RUNTIME['jwtKey'].encode(),header+b'.'+body,hashlib.sha256).digest()).rstrip(b'=')
        data.append({'id':uid,'email':email,'token':b'.'.join((header,body,signature)).decode()})
    sql('BEGIN;'+''.join(statements)+'COMMIT;')
    return data

run = 'nfr' + uuid.uuid4().hex[:10]
catalog = seed(run + 'catalog', 30, 50)
low = seed(run + 'low', 20)
high = seed(run + 'high', 200)
daily = seed(run + 'daily', 30)
exit_users = seed(run + 'exit', 30, 50)
browser = seed(run + 'browser', 1, 50)[0]
teacher = sql('SELECT id FROM learning.teachers WHERE active AND verified LIMIT 1;')
course = sql('SELECT id FROM groups.courses WHERE active LIMIT 1;')
assert teacher and course
schedule_users = catalog + [browser]
for start in range(0, len(schedule_users), 5):
    group = str(uuid.uuid4())
    sql(f"INSERT INTO groups.cohort_groups(id,course_id,teacher_id,age_cohort,slot,delta_limit,archived,created_at) VALUES ('{group}','{course}','{teacher}','adult','Лаб6 NFR',5,false,now());")
    for user in schedule_users[start:start+5]:
        sql(f"INSERT INTO groups.enrollments(id,student_id,course_id,group_id,score_at_entry,price_snapshot,status,reserved_until,created_at) VALUES ('{uuid.uuid4()}','{user['id']}','{course}','{group}',50,250,'Active',now(),now()); UPDATE identity.users SET balance=10000 WHERE id='{user['id']}';")
    # Fixture lessons are sequential across groups for the existing teacher.
    for lesson in range(8):
        offset = start * 10 + lesson * 2
        sql(f"INSERT INTO learning.lessons(id,group_id,teacher_id,title,starts_at,duration_minutes,meeting_url,recording_url,status) VALUES ('{uuid.uuid4()}','{group}','{teacher}','Заняття для вимірювання',now()+interval '{offset+24} hours',60,'https://example.test/lesson','','Scheduled');")
# A closed historical module is an explicit Exit prerequisite, not a bypass in production.
module=str(uuid.uuid4()); exit_group=str(uuid.uuid4())
sql(f"INSERT INTO groups.cohort_groups(id,course_id,teacher_id,age_cohort,slot,delta_limit,archived,created_at) VALUES('{exit_group}','{course}','{teacher}','adult','Лаб6 Exit NFR',5,false,now()); INSERT INTO learning.modules(id,group_id,title,starts_at,ends_at,status,closed_at) VALUES('{module}','{exit_group}','Ізольований модуль для вимірювання Exit',now()-interval '70 days',now()-interval '1 day','Closed',now());")
for user in exit_users:
    sql(f"INSERT INTO learning.module_participants(id,module_id,student_id,initial_score) VALUES('{uuid.uuid4()}','{module}','{user['id']}',50);")
code, bank, _ = role_client('admin').request('/api/admin/questions')
assert code == 200
answers = {q['id']:q['correctAnswer'] for q in bank}
fixture = {'baseUrl':RUNTIME['baseUrl'],'run':run,'catalog':catalog,'low':low,'high':high,'daily':daily,'exit':exit_users,'exitModuleId':module,'browser':{**browser,'password':RUNTIME['adminPassword']},'answers':answers}
path = LOCAL/'k6-fixtures.json'
path.write_text(json.dumps(fixture, ensure_ascii=False),encoding='utf-8')
sources = {p.relative_to(ROOT).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in (ROOT/'src').rglob('*') if p.is_file() and p.suffix in ('.cs','.csproj','.tsx','.ts','.css') and not any(x in p.parts for x in ('bin','obj','node_modules','dist'))}
(LOCAL/'nfr-environment.json').write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'run':run,'release':json.loads((LOCAL/'release-server.json').read_text(encoding='utf-8-sig')),'sourceHashes':sources,'fixtureCounts':{'catalogUsers':30,'scheduleLessonsPerUser':8,'lowDiagnostics':20,'highDiagnostics':200,'dailyUsers':30,'exitTests':30},'sameMachineGenerator':True},ensure_ascii=False,indent=2),encoding='utf-8')
print('Private k6 fixtures ready: 30 schedules with 8 lessons; 20/200 diagnostics; 30 daily tasks; 30 Exit tests.')
