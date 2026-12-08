"""Regression for public teacher assignment and guarded legacy cleanup, Lab6 only."""
import unittest,uuid,json,subprocess,os,hashlib
from datetime import datetime,timezone
from pathlib import Path
from lab6_support import ROOT,LOCAL,RUNTIME,sql,role_client,fixtures,Client
from test_components import JsonResult
from test_transactions import seed
OUT=LOCAL.parent/'admin-assignment';OUT.mkdir(exist_ok=True)
class AdminAssignment(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.admin=role_client('admin');cls.student=role_client('student');cls.support=role_client('support')
  cls.run_id=uuid.uuid4().hex[:8];cls.teacher=str(uuid.uuid4());cls.unverified=str(uuid.uuid4());cls.inactive=str(uuid.uuid4())
  for tid,name,active,verified in [(cls.teacher,'Публічний Олексій Тестович',True,True),(cls.unverified,'Неперевірений профіль',True,False),(cls.inactive,'Неактивний профіль',False,True)]:
   sql(f"INSERT INTO learning.teachers(id,display_name,subject,bio,photo_path,is_placeholder,verified,active,qualification) VALUES('{tid}','{name}','Математика','','',true,{str(verified).lower()},{str(active).lower()},'Синтетична кваліфікація');")
  code,cls.course,_=cls.admin.request('/api/management/courses','POST',{'title':'Регресія призначення '+cls.run_id,'description':'Ізольована перевірка профілю без акаунта.','context':'starter','pricePerLesson':250,'slots':['Середа · 15:00'],'active':True});assert code==200
  cls.groups=[]
 def setUp(self):
  self.group=str(uuid.uuid4());sql(f"INSERT INTO groups.cohort_groups(id,course_id,age_cohort,slot,delta_limit,archived,created_at) VALUES('{self.group}','{self.course['id']}','adult','Регресія призначення {self.run_id}',5,false,now());");self.groups.append(self.group)
 def assign(self,teacher,client=None):return (client or self.admin).request('/api/management/groups/'+self.group+'/teacher','PUT',{'teacherId':teacher})[0]
 def test_01_confirmed_public_profile_assigns_without_creating_account(self):
  self.assertEqual(204,self.assign(self.teacher));self.assertEqual(self.teacher,sql(f"SELECT teacher_id FROM groups.cohort_groups WHERE id='{self.group}';"));self.assertEqual('t',sql(f"SELECT user_id IS NULL FROM learning.teachers WHERE id='{self.teacher}';"))
  self.assertEqual(204,self.assign(self.teacher))
 def test_02_unverified_and_inactive_profiles_rejected(self):
  for tid in [self.unverified,self.inactive,str(uuid.uuid4())]:self.assertEqual(400,self.assign(tid))
  self.assertEqual('t',sql(f"SELECT teacher_id IS NULL FROM groups.cohort_groups WHERE id='{self.group}';"))
 def test_03_student_support_and_guest_cannot_assign(self):
  for client,code in [(self.student,403),(self.support,403),(Client(),401)]:self.assertEqual(code,self.assign(self.teacher,client))
 def test_04_archived_and_scheduled_group_protected(self):
  sql(f"UPDATE groups.cohort_groups SET archived=true WHERE id='{self.group}';");self.assertEqual(400,self.assign(self.teacher))
  sql(f"UPDATE groups.cohort_groups SET archived=false WHERE id='{self.group}';INSERT INTO learning.lessons(id,group_id,teacher_id,title,starts_at,duration_minutes,status,meeting_url,recording_url) VALUES('{uuid.uuid4()}','{self.group}','{self.teacher}','Захист розкладу',now()+interval '60 days',60,'Scheduled','https://example.test/lesson','');")
  self.assertEqual(400,self.assign(self.teacher))
 def test_05_linked_inactive_or_wrong_role_account_cannot_be_assigned(self):
  user=seed('assignment'+self.run_id,1,50)[0];tid=str(uuid.uuid4())
  sql(f"INSERT INTO learning.teachers(id,user_id,display_name,subject,bio,photo_path,is_placeholder,verified,active,qualification) VALUES('{tid}','{user['id']}','Невідповідний акаунт','Математика','','',true,true,true,'');")
  self.assertEqual(400,self.assign(tid))
  sql(f"UPDATE identity.users SET role='Teacher',is_active=false WHERE id='{user['id']}';");self.assertEqual(400,self.assign(tid))
  sql(f"UPDATE identity.users SET is_active=true WHERE id='{user['id']}';");self.assertEqual(204,self.assign(tid))
 def test_06_unlinked_profile_does_not_grant_teacher_access_to_student(self):
  self.assertEqual(204,self.assign(self.teacher));self.assertEqual(403,self.student.request('/api/teacher/overview')[0])
 def test_07_cleanup_dry_run_guards_user_history_and_then_removes_only_fixture(self):
  stamp=datetime.now(timezone.utc).strftime('%Y%m%d%H%M%S');cid,gid,tid,lid,hwid=[str(uuid.uuid4()) for _ in range(5)]
  sql(f"INSERT INTO groups.courses(id,title,description,context,price_per_lesson,slots_json,active) VALUES('{cid}','Перевірка інтеграції lab5.{stamp}','Тест очищення','starter',250,'[\"Тест\"]',false);INSERT INTO learning.teachers(id,display_name,subject,bio,photo_path,is_placeholder,verified,active,qualification) VALUES('{tid}','Перевірка викладача lab5.{stamp}','Математика','','',true,false,false,'');INSERT INTO groups.cohort_groups(id,course_id,teacher_id,age_cohort,slot,delta_limit,archived,created_at) VALUES('{gid}','{cid}','{tid}','adult','Тест',5,false,now());INSERT INTO learning.lessons(id,group_id,teacher_id,title,starts_at,duration_minutes,status,meeting_url,recording_url) VALUES('{lid}','{gid}','{tid}','Тестове заняття',now()-interval '1 day',60,'Cancelled','','');INSERT INTO learning.homeworks(id,lesson_id,title,description,due_at,material_url) VALUES('{hwid}','{lid}','Тестове ДЗ','Тест',now(),'');")
  source=(ROOT/'scripts/sql/clean-integration-fixtures.sql').read_text(encoding='utf-8');narrow=source.replace('[0-9]{14}',stamp)
  cfg=json.loads((ROOT/'.local/appsettings.local.json').read_text(encoding='utf-8-sig'));env={**os.environ,'PGPASSWORD':cfg['Development']['DatabasePassword'],'PGCLIENTENCODING':'UTF8'}
  def cleanup(apply):return subprocess.run([str(ROOT/'.local/postgresql/pgsql/bin/psql.exe'),'-X','-q','-A','-t','-h','127.0.0.1','-p','55432','-U','mathhub','-d',RUNTIME['database'],'-v','ON_ERROR_STOP=1','-v','apply='+str(apply).lower()],input=narrow,env=env,capture_output=True,text=True,encoding='utf-8')
  dry=cleanup(False);self.assertEqual(0,dry.returncode,dry.stderr);self.assertEqual('1',sql(f"SELECT count(*) FROM groups.courses WHERE id='{cid}';"))
  user=seed('cleanupguard'+self.run_id,1,50)[0];eid=str(uuid.uuid4())
  sql(f"INSERT INTO groups.enrollments(id,student_id,course_id,group_id,score_at_entry,price_snapshot,status,reserved_until,created_at) VALUES('{eid}','{user['id']}','{cid}','{gid}',50,250,'Active',now(),now());")
  blocked=cleanup(True);self.assertNotEqual(0,blocked.returncode);self.assertIn('nothing deleted',blocked.stderr)
  self.assertEqual('1',sql(f"SELECT count(*) FROM learning.homeworks WHERE id='{hwid}';"))
  sql(f"DELETE FROM groups.enrollments WHERE id='{eid}';")
  applied=cleanup(True);self.assertEqual(0,applied.returncode,applied.stderr)
  self.assertEqual('0',sql(f"SELECT count(*) FROM groups.courses WHERE id='{cid}';"));self.assertEqual('1',sql(f"SELECT count(*) FROM identity.users WHERE id='{user['id']}';"));self.assertEqual('1',sql(f"SELECT count(*) FROM learning.teachers WHERE id='{self.teacher}';"))
  self.assertEqual(0,cleanup(True).returncode)
  (OUT/'cleanup-test.json').write_text(json.dumps({'dryRunNoDeletion':True,'userHistoryGuard':True,'unrelatedDataPreserved':True,'repeatSafe':True,'sourceSha256':hashlib.sha256(source.encode()).hexdigest(),'scope':'isolated fixture narrowed to unique timestamp; no main DB writes'},indent=2),encoding='utf-8')
 @classmethod
 def tearDownClass(cls):
  sql(f"UPDATE groups.cohort_groups SET teacher_id=NULL WHERE id='{cls.groups[0]}';")
  f=fixtures();(OUT/'ui-fixtures.json').write_text(json.dumps({'baseUrl':RUNTIME['baseUrl'],'admin':f['accounts']['admin'],'groupId':cls.groups[0],'teacherId':cls.teacher,'teacherName':'Публічний Олексій Тестович'},ensure_ascii=False),encoding='utf-8')
if __name__=='__main__':
 result=unittest.TextTestRunner(verbosity=2,resultclass=JsonResult).run(unittest.defaultTestLoader.loadTestsFromTestCase(AdminAssignment))
 (OUT/'api.json').write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'count':result.testsRun,'passed':result.testsRun-len(result.failures)-len(result.errors),'records':result.records},ensure_ascii=False,indent=2),encoding='utf-8')
 raise SystemExit(not result.wasSuccessful())
