"""Real PostgreSQL transactions and time boundaries, on Lab6 fixtures only."""
import unittest,uuid,json,time,concurrent.futures
from datetime import datetime,timezone
from lab6_support import Client,role_client,fixtures,LOCAL,sql,jwt
from test_components import JsonResult
def seed(kind,count,score=None):
 data=[];values=[]
 for i in range(count):
  email=f'{kind}.{i}@lab6.example.test';uid=str(uuid.uuid4())
  existing=sql(f"SELECT id FROM identity.users WHERE email='{email}';")
  if existing:uid=existing
  else:
   score_sql='NULL' if score is None else str(score)
   values.append(f"('{uid}','{email}','Навантаження {kind} {i}',(SELECT password_hash FROM identity.users WHERE role='Administrator' LIMIT 1),'Student',true,false,0,NULL,'2000-01-01',true,0,NULL,{score_sql},NULL,NULL)")
  data.append({'id':uid,'email':email})
 if values:sql('INSERT INTO identity.users(id,email,display_name,password_hash,role,email_confirmed,extended_group_consent,balance,low_balance_since,birth_date,is_active,failed_logins,locked_until,math_score,last_test_at,waiting_since) VALUES '+','.join(values)+';')
 for item in data:item['token']=jwt(item['id'],'Student')
 return data
class Transactions(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.f=fixtures();cls.admin=role_client('admin');cls.students=seed('race'+uuid.uuid4().hex[:8],20,50);cls.cs=[Client(x['token']) for x in cls.students];cls.student=role_client('student');cls.teacher=role_client('teacher');cls.uid=cls.f['accounts']['student']['id']
  code,cls.course,_=cls.admin.request('/api/management/courses','POST',{'title':'Конкурентна перевірка Лаб6','description':'Окремий тестовий курс','context':'starter','pricePerLesson':250,'slots':['Середа · 19:00'],'active':True});assert code==200
 def test_01_twelve_concurrent_reserves_never_overfill(self):
  def reserve(c):return c.request('/api/student/enrollments','POST',{'courseId':self.course['id'],'slot':'Середа · 19:00','requestId':str(uuid.uuid4())})
  with concurrent.futures.ThreadPoolExecutor(max_workers=12) as pool:results=list(pool.map(reserve,self.cs[:12]))
  self.assertTrue(all(x[0]==200 for x in results),[x[0] for x in results]);counts={}
  for _,d,_ in results:counts[d['groupId']]=counts.get(d['groupId'],0)+1
  self.assertEqual([2,5,5],sorted(counts.values()))
 def test_02_duplicate_student_reserve_is_atomic(self):
  c=self.cs[12]
  def reserve(_):return c.request('/api/student/enrollments','POST',{'courseId':self.course['id'],'slot':'Середа · 19:00','requestId':str(uuid.uuid4())})
  with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:codes=[x[0] for x in pool.map(reserve,range(4))]
  self.assertEqual(1,codes.count(200));self.assertEqual(3,codes.count(409))
 def test_03_same_request_key_returns_same_reservation(self):
  body={'courseId':self.course['id'],'slot':'Середа · 19:00','requestId':str(uuid.uuid4())};c=self.cs[13]
  with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:res=list(pool.map(lambda _:c.request('/api/student/enrollments','POST',body),range(4)))
  self.assertTrue(all(x[0]==200 for x in res));self.assertEqual(1,len({x[1]['id'] for x in res}))
 def test_04_concurrent_wallet_replay_credits_once(self):
  uid=self.students[14]['id'];c=self.cs[14];body={'amount':300,'requestId':str(uuid.uuid4()),'scenario':'success'}
  with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:res=list(pool.map(lambda _:c.request('/api/portal/students/'+uid+'/wallet','POST',body),range(8)))
  self.assertTrue(all(x[0]==204 for x in res),[x[0] for x in res]);self.assertEqual('300.00',sql(f"SELECT balance FROM identity.users WHERE id='{uid}';"));self.assertEqual('1',sql(f"SELECT count(*) FROM billing.ledger WHERE student_id='{uid}' AND request_id='{body['requestId']}';"))
 def test_05_expired_reserve_cannot_be_paid(self):
  c=self.cs[15];code,d,_=c.request('/api/student/enrollments','POST',{'courseId':self.course['id'],'slot':'Середа · 19:00','requestId':str(uuid.uuid4())});self.assertEqual(200,code)
  sql(f"UPDATE groups.enrollments SET reserved_until=now()-interval '1 second' WHERE id='{d['id']}';")
  code,result,_=c.request('/api/student/enrollments/'+d['id']+'/payment','POST',{'requestId':str(uuid.uuid4())});self.assertEqual(200,code);self.assertFalse(result['confirmed']);self.assertIsNone(result['enrollment']);self.assertEqual('Refunded',sql(f"SELECT status FROM billing.payments WHERE enrollment_id='{d['id']}';"));self.assertEqual('0',sql(f"SELECT count(*) FROM billing.ledger WHERE student_id='{self.students[15]['id']}' AND kind='EnrollmentCredit';"))
 def test_06_waiting_consent_after_seven_days(self):
  uid=self.students[16]['id'];sql(f"UPDATE identity.users SET waiting_since=now()-interval '7 days 1 minute' WHERE id='{uid}';")
  code,_,_=self.cs[16].request('/api/portal/students/'+uid+'/group-consent','POST');self.assertEqual(204,code);self.assertEqual('t',sql(f"SELECT extended_group_consent FROM identity.users WHERE id='{uid}';"))
 def test_07_retake_allowed_after_thirty_days(self):
  uid=self.students[17]['id'];sql(f"UPDATE identity.users SET last_test_at=now()-interval '30 days 1 minute' WHERE id='{uid}';")
  code,d,_=self.cs[17].request('/api/student/tests','POST',{'context':'starter'});self.assertEqual(200,code);self.assertEqual('InProgress',d['status'])
 def test_08_grace_period_blocks_materials_but_not_schedule(self):
  original=sql(f"SELECT balance,coalesce(low_balance_since::text,'') FROM identity.users WHERE id='{self.uid}';").split('|',1)
  sql(f"UPDATE identity.users SET balance=0,low_balance_since=now()-interval '7 days 1 minute' WHERE id='{self.uid}';")
  try:
   code,d,_=self.student.request('/api/learning/students/'+self.uid);self.assertEqual(200,code);self.assertTrue(len(d['lessons'])>0)
   code,_,_=self.student.request('/api/learning/homework/'+self.f['homeworkId']+'/submissions','POST',{'text':'Перевірка пільгового періоду'});self.assertEqual(403,code)
  finally:
   restored_time="NULL" if not original[1] else "'"+original[1]+"'"
   sql(f"UPDATE identity.users SET balance={original[0]},low_balance_since={restored_time} WHERE id='{self.uid}';")
 def test_09_teacher_grade_out_of_range_rejected(self):
  code,d,_=self.teacher.request('/api/teacher/overview');self.assertEqual(200,code);submission=d['submissions'][0]['id']
  for grade in [0,101]:
   code,_,_=self.teacher.request('/api/teacher/submissions/'+submission+'/grade','PUT',{'grade':grade,'feedback':'Перевірка межі'});self.assertEqual(400,code)
 def test_10_database_constraints_reject_invalid_score(self):
  uid=self.students[18]['id']
  with self.assertRaises(RuntimeError):sql(f"UPDATE identity.users SET math_score=101 WHERE id='{uid}';")
  self.assertEqual('50',sql(f"SELECT math_score FROM identity.users WHERE id='{uid}';"))
if __name__=='__main__':
 result=unittest.TextTestRunner(verbosity=2,resultclass=JsonResult).run(unittest.defaultTestLoader.loadTestsFromTestCase(Transactions));(LOCAL/'transactions.json').write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'count':result.testsRun,'passed':result.testsRun-len(result.failures)-len(result.errors),'records':result.records},ensure_ascii=False,indent=2),encoding='utf-8');raise SystemExit(not result.wasSuccessful())
