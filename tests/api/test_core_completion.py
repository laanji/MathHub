"""Acceptance of Lab5 core requirements; guarded isolated PostgreSQL only.
Run after scripts/lab6/Start-Lab6.ps1 and tests/api/prepare_scenarios.py.
Only synthetic users and courses are created. Original bank/policy are restored.
"""
import unittest,uuid,json,concurrent.futures
from datetime import datetime,timezone
from pathlib import Path
from lab6_support import Client,role_client,LOCAL,sql
from test_transactions import seed
from test_components import JsonResult

class CoreCompletion(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.admin=role_client('admin');cls.student=role_client('student')
  code,cls.contexts,_=Client().request('/api/contexts');assert code==200
  code,bank,_=cls.admin.request('/api/admin/questions');assert code==200
  cls.bank={q['id']:q for q in bank};cls.runs=[]
 def expect(self,client,path,method='GET',body=None,code=200):
  status,data,_=client.request(path,method,body);self.assertEqual(code,status,(path,status,data));return data
 def question(self,**changes):
  q=dict(context='starter',text='Обчисліть 5 : 2.',topic='Ділення',options=[],correctAnswer='2.5',difficulty=7,active=True,explanation='П’ять поділити на два дорівнює 2,5.',answerType='Numeric',numericTolerance=0)
  q.update(changes);return q
 def test_01_all_contexts_strict_window_coverage_and_idempotence(self):
  users=iter(seed('core'+uuid.uuid4().hex[:8],len(self.contexts)*3))
  answer_types=set()
  for context in self.contexts:
   for pattern in ['correct','wrong','alternate']:
    with self.subTest(context=context['id'],pattern=pattern):
     user=next(users);client=Client(user['token']);theta=context['initialTheta'];seen=set();topics=set()
     current=self.expect(client,'/api/student/tests','POST',{'context':context['id']});count=0
     while current['status']=='InProgress':
      q=current['question'];stored=self.bank[q['id']];answer_types.add(q['answerType'])
      self.assertNotIn(q['id'],seen);self.assertLessEqual(abs(stored['difficulty']-theta),5.00000001)
      self.assertNotIn('correctAnswer',q);self.assertNotIn('difficulty',q)
      seen.add(q['id']);topics.add(q['topic']);correct=pattern=='correct' or pattern=='alternate' and count%2==0
      if correct:answer=stored['correctAnswer']
      elif q['answerType']=='Numeric':answer=str(float(stored['correctAnswer'].replace(',','.'))+1000)
      else:answer=next(o for o in q['options'] if o!=stored['correctAnswer'])
      command={'questionId':q['id'],'answer':answer,'requestId':str(uuid.uuid4()),'version':current['version']}
      current=self.expect(client,'/api/student/tests/'+current['id']+'/answers','POST',command)
      replay=self.expect(client,'/api/student/tests/'+current['id']+'/answers','POST',command)
      self.assertEqual(current,replay)
      theta=float(sql(f"SELECT theta FROM assessment.tests WHERE id='{current['id']}';"));count+=1
      self.assertLessEqual(count,20)
     self.assertEqual('Completed',current['status']);self.assertTrue(set(context['topics'])<=topics)
     self.assertGreaterEqual(count,15);self.assertEqual(str(current['result']['mathScore']),sql(f"SELECT math_score FROM identity.users WHERE id='{user['id']}';"))
     self.runs.append({'context':context['id'],'pattern':pattern,'questions':count,'keyTopicsCovered':len(set(context['topics'])&topics),'score':current['result']['mathScore']})
  self.assertEqual({'SingleChoice','Numeric'},answer_types)
 def test_02_admin_only_policy_and_mail_status(self):
  for path in ['/api/management/age-cohorts','/api/management/mail']:
   self.expect(Client(),path,code=401);self.expect(self.student,path,code=403);self.expect(role_client('teacher'),path,code=403)
  status=self.expect(self.admin,'/api/management/mail');self.assertEqual('File',status['mode'])
  self.assertFalse({'password','userName','host'}&set(status))
 def test_03_question_validation_and_immutable_versions(self):
  original=self.question();created=self.expect(self.admin,'/api/admin/questions','POST',original,201)
  self.assertEqual('Numeric',created['answerType']);self.assertEqual('Starter',created['rank'])
  changed=self.expect(self.admin,'/api/admin/questions/'+created['id'],'PUT',{**original,'correctAnswer':'3','text':'Скільки буде 6 : 2?'})
  self.assertNotEqual(created['id'],changed['id']);self.assertEqual(created['version']+1,changed['version'])
  self.assertEqual('f|2.5',sql(f"SELECT active,correct_answer FROM assessment.questions WHERE id='{created['id']}';"))
  for command,status in [({k:v for k,v in original.items() if k!='difficulty'},400),({**original,'rank':'Master'},400),({**original,'explanation':''},400),({**original,'options':['1','2','3','4']},422),({**original,'numericTolerance':0.0000001},422),({**original,'answerType':'SingleChoice','correctAnswer':'2','options':['1','2','3',' 4']},422)]:
   self.expect(self.admin,'/api/admin/questions','POST',command,status)
  sql(f"UPDATE assessment.questions SET active=false WHERE id='{changed['id']}';")
 def test_04_policy_validation_concurrency_and_preserved_groups(self):
  path='/api/management/age-cohorts';initial=self.expect(self.admin,path)
  oldgroups=sql("SELECT coalesce(json_agg(row_to_json(g) ORDER BY id)::text,'[]') FROM (SELECT id,cohort_definition_id,age_cohort FROM groups.cohort_groups) g;")
  try:
   for bounds in [[{'name':'A','minAge':5,'maxAge':10},{'name':'B','minAge':12,'maxAge':100}],[{'name':'A','minAge':5,'maxAge':11},{'name':'B','minAge':11,'maxAge':100}]]:
    self.expect(self.admin,path,'PUT',{'version':initial['version'],'cohorts':bounds},422)
   policies=[[{'name':'Учні A','minAge':5,'maxAge':17},{'name':'Дорослі A','minAge':18,'maxAge':100}],[{'name':'Учні B','minAge':5,'maxAge':17},{'name':'Дорослі B','minAge':18,'maxAge':100}]]
   with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
    results=list(pool.map(lambda cohorts:self.admin.request(path,'PUT',{'version':initial['version'],'cohorts':cohorts}),policies))
   self.assertEqual([200,409],sorted(r[0] for r in results))
   selected=self.expect(self.admin,path);self.assertEqual(initial['version']+1,selected['version'])
   self.assertEqual(oldgroups,sql("SELECT coalesce(json_agg(row_to_json(g) ORDER BY id)::text,'[]') FROM (SELECT id,cohort_definition_id,age_cohort FROM groups.cohort_groups) g;"))
   course=self.expect(self.admin,'/api/management/courses','POST',{'title':'Вікові когорти — перевірка','description':'Тільки ізольована БД','context':'starter','pricePerLesson':250,'slots':['Середа · 19:00'],'active':True})
   user=seed('cohort'+uuid.uuid4().hex[:8],1,50)[0]
   enrollment=self.expect(Client(user['token']),'/api/student/enrollments','POST',{'courseId':course['id'],'slot':'Середа · 19:00','requestId':str(uuid.uuid4())})
   cohort_name=next(c['name'] for c in selected['cohorts'] if c['minAge']==18)
   actual=sql(f"SELECT a.revision,a.name FROM groups.cohort_groups g JOIN groups.age_cohorts a ON a.id=g.cohort_definition_id WHERE g.id='{enrollment['groupId']}';")
   self.assertEqual(str(selected['version'])+'|'+cohort_name,actual)
  finally:
   latest=self.expect(self.admin,path);self.expect(self.admin,path,'PUT',{'version':latest['version'],'cohorts':initial['cohorts']})
 def test_05_exhausted_window_never_uses_distant_question(self):
  active=sql("SELECT id FROM assessment.questions WHERE context='starter' AND active;").splitlines()
  far=self.expect(self.admin,'/api/admin/questions','POST',self.question(difficulty=100,active=False),201)
  try:
   sql(f"UPDATE assessment.questions SET active=false WHERE context='starter';UPDATE assessment.questions SET active=true WHERE id='{far['id']}';")
   user=seed('emptybank'+uuid.uuid4().hex[:8],1)[0]
   self.expect(Client(user['token']),'/api/student/tests','POST',{'context':'starter'},409)
   self.assertEqual('0',sql(f"SELECT count(*) FROM assessment.tests WHERE student_id='{user['id']}';"))
   self.assertEqual('t',sql(f"SELECT math_score IS NULL FROM identity.users WHERE id='{user['id']}';"))
  finally:
   ids=','.join("'"+x+"'" for x in active)
   sql(f"UPDATE assessment.questions SET active=false WHERE context='starter';UPDATE assessment.questions SET active=true WHERE id IN ({ids});")
 def test_06_numeric_input_survives_question_archival(self):
  active=sql("SELECT id FROM assessment.questions WHERE context='starter' AND active;").splitlines()
  q=self.expect(self.admin,'/api/admin/questions','POST',self.question(active=False),201)
  try:
   sql(f"UPDATE assessment.questions SET active=false WHERE context='starter';UPDATE assessment.questions SET active=true WHERE id='{q['id']}';")
   user=seed('numeric'+uuid.uuid4().hex[:8],1)[0];client=Client(user['token'])
   test=self.expect(client,'/api/student/tests','POST',{'context':'starter'});self.assertEqual('Numeric',test['question']['answerType'])
   self.expect(self.admin,'/api/admin/questions/'+q['id'],'PUT',self.question(active=False,correctAnswer='3',text='Обчисліть 6 : 2.'))
   command={'questionId':q['id'],'answer':'NaN','requestId':str(uuid.uuid4()),'version':0}
   self.expect(client,'/api/student/tests/'+test['id']+'/answers','POST',command,422)
   self.assertEqual('0',sql(f"SELECT count(*) FROM assessment.test_answers WHERE test_id='{test['id']}';"))
   result=self.expect(client,'/api/student/tests/'+test['id']+'/answers','POST',{**command,'answer':'2,50'})
   self.assertEqual('InsufficientData',result['status']);self.assertIsNone(result['result'])
   self.assertEqual('t',sql(f"SELECT correct FROM assessment.test_answers WHERE test_id='{test['id']}';"))
   self.assertEqual('t',sql(f"SELECT math_score IS NULL FROM identity.users WHERE id='{user['id']}';"))
  finally:
   ids=','.join("'"+x+"'" for x in active)
   sql(f"UPDATE assessment.questions SET active=false WHERE context='starter';UPDATE assessment.questions SET active=true WHERE id IN ({ids});")

if __name__=='__main__':
 result=unittest.TextTestRunner(verbosity=2,resultclass=JsonResult).run(unittest.defaultTestLoader.loadTestsFromTestCase(CoreCompletion))
 output=LOCAL.parent/'lab5-completion';output.mkdir(exist_ok=True)
 (output/'core-api.json').write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'databaseScope':'isolated Lab6 only','count':result.testsRun,'passed':result.testsRun-len(result.failures)-len(result.errors),'records':result.records,'diagnosticRuns':CoreCompletion.runs},ensure_ascii=False,indent=2),encoding='utf-8')
 raise SystemExit(not result.wasSuccessful())
