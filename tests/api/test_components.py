"""API/component checks against an isolated real PostgreSQL instance. Run after Lab6 fixtures."""
import unittest,json,time,uuid,base64,io,zipfile
from datetime import datetime,timezone
from lab6_support import Client,role_client,fixtures,BASE,LOCAL,sql
class Components(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.f=fixtures();cls.student=role_client('student');cls.other=role_client('other');cls.admin=role_client('admin');cls.parent=role_client('parent');cls.teacher=role_client('teacher');cls.support=role_client('support');cls.uid=cls.f['accounts']['student']['id'];cls.child=cls.f['accounts']['child']['id']
 def expect(self,c,path,status=200,method='GET',body=None,**kw):
  code,data,headers=c.request(path,method,body,**kw);self.assertEqual(status,code,f'{method} {path}: {str(data)[:250]}');return data,headers
 def test_health_json_and_real_database(self):
  d,h=self.expect(Client(),'/health');self.assertEqual('PostgreSQL',d['database']);self.assertIn('application/json',h['Content-Type'])
 def test_public_catalog_hides_answer_keys(self):
  courses,_=self.expect(Client(),'/api/courses');self.assertGreaterEqual(len(courses),3);self.assertTrue(all(c['pricePerLesson']>0 for c in courses));q,_=self.expect(Client(),'/api/practice');self.assertEqual(5,len(q));self.assertNotIn('correctAnswer',json.dumps(q))
 def test_guest_practice_is_server_scored(self):
  q,_=self.expect(Client(),'/api/practice');d,_=self.expect(Client(),'/api/practice',method='POST',body={'answers':{x['id']:x['options'][0] for x in q}});self.assertIn('correct',d)
 def test_anonymous_private_endpoints_denied(self):
  for path in ['/api/auth/me','/api/student/tests/current','/api/management/overview','/api/teacher/overview','/api/portal/tickets']:
   with self.subTest(path=path):self.expect(Client(),path,401)
 def test_student_cannot_be_staff(self):
  for path in ['/api/management/overview','/api/management/audit','/api/teacher/overview']:
   with self.subTest(path=path):self.expect(self.student,path,403)
 def test_teacher_cannot_manage_catalog(self):self.expect(self.teacher,'/api/management/overview',403)
 def test_support_cannot_manage_groups(self):self.expect(self.support,'/api/management/overview',403)
 def test_foreign_learning_and_wallet_denied(self):
  self.expect(self.other,'/api/learning/students/'+self.uid,403);self.expect(self.other,'/api/portal/students/'+self.uid+'/wallet',403)
 def test_parent_can_only_read_linked_child(self):
  self.expect(self.parent,'/api/learning/students/'+self.child);self.expect(self.parent,'/api/learning/students/'+self.uid,403)
 def test_child_cannot_pay_own_wallet(self):
  self.expect(role_client('child'),'/api/portal/students/'+self.child+'/wallet',403,'POST',{'amount':100,'requestId':str(uuid.uuid4()),'scenario':'success'})
 def test_malformed_json_is_safe(self):
  d,_=self.expect(self.student,'/api/auth/profile',400,'PUT',raw=b'{broken');self.assertNotIn('stack',str(d).lower())
 def test_unknown_json_property_rejected(self):self.expect(self.student,'/api/auth/profile',400,'PUT',{'displayName':'Test','role':'Administrator'})
 def test_missing_request_id_rejected(self):self.expect(self.student,'/api/student/enrollments',400,'POST',{'courseId':self.f['courseId'],'slot':'Субота · 11:00','requestId':'00000000-0000-0000-0000-000000000000'})
 def test_foreign_test_not_found(self):
  d,_=self.expect(self.student,'/api/student/tests/current');self.expect(self.other,'/api/student/tests/'+d['id'],404)
 def test_retake_before_thirty_days_denied(self):self.expect(self.student,'/api/student/tests',409,'POST',{'context':'starter'})
 def test_unknown_context_rejected(self):self.expect(self.student,'/api/student/tests',400,'POST',{'context':'unknown'})
 def test_wallet_rejects_bad_precision_limits_and_scenario(self):
  for amount,scenario in [(0,'success'),(100001,'success'),(1.001,'success'),(10,'invented')]:
   with self.subTest(amount=amount,scenario=scenario):self.expect(self.student,'/api/portal/students/'+self.uid+'/wallet',400,'POST',{'amount':amount,'requestId':str(uuid.uuid4()),'scenario':scenario})
 def test_declined_payment_does_not_change_balance(self):
  path='/api/portal/students/'+self.uid+'/wallet';before,_=self.expect(self.student,path);self.expect(self.student,path,400,'POST',{'amount':100,'requestId':str(uuid.uuid4()),'scenario':'declined'});after,_=self.expect(self.student,path);self.assertEqual(before['balance'],after['balance'])
 def test_daily_replay_does_not_rewrite_result(self):
  daily,_=self.expect(self.student,'/api/portal/daily');before,_=self.expect(self.student,'/api/auth/me');self.expect(self.student,'/api/portal/daily',method='POST',body={'answer':daily['options'][1]});after,_=self.expect(self.student,'/api/auth/me');self.assertEqual(before['mathScore'],after['mathScore']);self.assertEqual('1',sql(f"SELECT count(*) FROM gamification.daily_answers WHERE student_id='{self.uid}' AND day=(now() AT TIME ZONE 'Europe/Kyiv')::date;"))
 def test_support_sees_profile_and_not_password_hash(self):
  d,_=self.expect(self.support,'/api/portal/support/users/'+self.uid);self.assertIn('profile',d);self.assertNotIn('password',json.dumps(d).lower())
 def test_markup_stored_as_data(self):
  payload='<img src=x onerror=alert(1)>';d,_=self.expect(self.student,'/api/portal/tickets',method='POST',body={'subject':'Перевірка тексту','text':payload});self.assertIn('id',d)
 def test_private_upload_requires_owner(self):
  data=base64.b64encode(b'%PDF-1.7\n%%EOF').decode();d,_=self.expect(self.student,'/api/learning/files',method='POST',body={'name':'test.pdf','base64':data});self.expect(self.other,'/api/learning/files/'+d['id'],403);_,h=self.expect(self.student,'/api/learning/files/'+d['id']);self.assertIn('attachment',h['Content-Disposition']);self.assertEqual('nosniff',h['X-Content-Type-Options'])
 def test_fake_extension_and_invalid_base64_rejected(self):
  for name,data in [('fake.png',base64.b64encode(b'<script/>').decode()),('file.exe',base64.b64encode(b'MZ123').decode()),('x.pdf','!not-base64!')]:
   with self.subTest(name=name):self.expect(self.student,'/api/learning/files',400,'POST',{'name':name,'base64':data})
 def test_docx_trailing_invalid_xml_rejected_at_api(self):
  ms=io.BytesIO()
  with zipfile.ZipFile(ms,'w') as z:z.writestr('[Content_Types].xml','<Types/>');z.writestr('word/document.xml','<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"/><another/>')
  self.expect(self.student,'/api/learning/files',400,'POST',{'name':'broken.docx','base64':base64.b64encode(ms.getvalue()).decode()})
 def test_ten_megabyte_limit(self):self.expect(self.student,'/api/learning/files',400,'POST',{'name':'large.pdf','base64':base64.b64encode(b'%PDF-'+b'0'*(10*1024*1024)).decode()})
 def test_security_headers(self):
  _,h=self.expect(Client(),'/');self.assertIn("frame-ancestors 'none'",h['Content-Security-Policy']);self.assertEqual('DENY',h['X-Frame-Options']);self.assertNotIn('Server',h)
 def test_cross_origin_mutation_denied(self):self.expect(self.student,'/api/auth/profile',403,'PUT',{'displayName':'Changed'},headers={'Origin':'https://attacker.example'})
 def test_private_files_not_served(self):
  for path in ['/.git/config','/.local/appsettings.local.json','/appsettings.json','/backup.dump','/source.cs']:
   with self.subTest(path=path):self.expect(Client(),path,404)
 def test_page_metadata_no_tokens_in_canonical(self):
  d,h=self.expect(Client(),'/access?token=not-a-real-token&purpose=Verify');self.assertIn('href="'+BASE+'/access"',d);self.assertIn('noindex',h['X-Robots-Tag']);self.assertIn('Підтвердження email',d)
 def test_unknown_page_is_404(self):self.expect(Client(),'/this-page-does-not-exist',404)
 def test_api_account_not_cached(self):_,h=self.expect(self.student,'/api/auth/me');self.assertIn('no-store',h['Cache-Control'])
 def test_admin_course_validation(self):
  self.expect(self.admin,'/api/management/courses',400,'POST',{'title':'Bad','description':'Test','context':'starter','pricePerLesson':0,'slots':['A'],'active':True})
 def test_verified_teacher_has_own_overview(self):
  data,_=self.expect(self.teacher,'/api/teacher/overview');self.assertIn('lessons',data)
 def test_admin_archive_with_scheduled_lesson_rejected(self):self.expect(self.admin,'/api/management/groups/'+self.f['groupId']+'/archive',400,'POST')
class JsonResult(unittest.TextTestResult):
 def __init__(self,*a,**k):super().__init__(*a,**k);self.records=[]
 def startTest(self,test):self.started=time.perf_counter();super().startTest(test)
 def addSuccess(self,test):super().addSuccess(test);self.records.append({'test':test.id(),'status':'passed','ms':round((time.perf_counter()-self.started)*1000,2)})
 def addFailure(self,test,err):super().addFailure(test,err);self.records.append({'test':test.id(),'status':'failed','error':self._exc_info_to_string(err,test)})
 def addError(self,test,err):super().addError(test,err);self.records.append({'test':test.id(),'status':'error','error':self._exc_info_to_string(err,test)})
if __name__=='__main__':
 result=unittest.TextTestRunner(verbosity=2,resultclass=JsonResult).run(unittest.defaultTestLoader.loadTestsFromTestCase(Components));(LOCAL/'components.json').write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'count':result.testsRun,'passed':result.testsRun-len(result.failures)-len(result.errors),'records':result.records},ensure_ascii=False,indent=2),encoding='utf-8');raise SystemExit(not result.wasSuccessful())
