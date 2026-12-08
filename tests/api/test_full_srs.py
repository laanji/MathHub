"""Full-SRS acceptance on guarded local Lab6 PostgreSQL; synthetic fixtures only."""
import unittest, uuid, json, io, base64, urllib.request, concurrent.futures, time
from datetime import datetime, timezone, timedelta
from pathlib import Path
from lab6_support import Client, role_client, fixtures, LOCAL, BASE, CONTEXT, sql, jwt
from test_transactions import seed
from test_components import JsonResult

OUT = LOCAL.parent / 'srs-completion'
OUT.mkdir(exist_ok=True)
PNG = base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==')

class FullSrs(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.admin=role_client('admin');cls.teacher=role_client('teacher');cls.support=role_client('support')
  cls.parent=role_client('parent');cls.child=role_client('child');cls.other=role_client('other')
  cls.f=fixtures();cls.child_id=cls.f['accounts']['child']['id'];cls.run_id=uuid.uuid4().hex[:8]
  cls.users=seed('srs'+cls.run_id,4,50)
  for user,name in zip(cls.users,['Перевірка Олексій Тестович','Перевірка Марина Тестівна','Перевірка Андрій Тестович','Перевірка Софія Тестівна']):sql(f"UPDATE identity.users SET display_name='{name}' WHERE id='{user['id']}';")
  cls.clients=[Client(x['token']) for x in cls.users]
  status,overview,_=cls.admin.request('/api/management/overview');assert status==200
  teacher_user=seed('srs-teacher'+cls.run_id,1,50)[0];teacher_id=str(uuid.uuid4())
  sql(f"UPDATE identity.users SET role='Teacher',display_name='Викладач Олена Тестівна' WHERE id='{teacher_user['id']}';INSERT INTO learning.teachers(id,user_id,display_name,subject,bio,photo_path,is_placeholder,verified,active,qualification) VALUES('{teacher_id}','{teacher_user['id']}','Викладач Олена Тестівна','Математика','Синтетичний профіль для незалежного тестового розкладу.','',true,false,true,'');")
  cls.teacher=Client(jwt(teacher_user['id'],'Teacher'))
  status,upload,_=cls.teacher.request('/api/learning/files','POST',{'name':'synthetic-qualification.png','base64':base64.b64encode(PNG).decode()});assert status==200
  status,_,_=cls.teacher.request('/api/school/teacher/documents','POST',{'uploadId':upload['id'],'title':'Синтетична кваліфікація тестового викладача'});assert status==204
  status,documents,_=cls.admin.request('/api/school/management/overview');assert status==200
  document=next(d for d in documents['documents'] if d['uploadId']==upload['id'])
  status,_,_=cls.admin.request('/api/school/management/documents/'+document['id'],'PUT',{'accepted':True,'reason':'Синтетичний документ лише для ізольованого тесту.'});assert status==204
  status,overview,_=cls.admin.request('/api/management/overview');assert status==200
  cls.profile=next(t for t in overview['teachers'] if t['id']==teacher_id)
  status,cls.course,_=cls.admin.request('/api/management/courses','POST',dict(title='Математика: від бази до впевненості',description='Синтетичний курс для перевірки початкового ТЗ.',context='starter',pricePerLesson=250,slots=['Середа · 18:00'],active=True,teacherId=cls.profile['id'],comparisonPrice=400))
  assert status==200,(status,cls.course)
  cls.enrollments=[]
  for c in cls.clients[:3]:
   status,e,_=c.request('/api/student/enrollments','POST',{'courseId':cls.course['id'],'slot':cls.course['slotsJson'] and 'Середа · 18:00','requestId':str(uuid.uuid4())});assert status==200,(status,e)
   status,p,_=c.request('/api/student/enrollments/'+e['id']+'/payment','POST',{'requestId':str(uuid.uuid4())});assert status==200 and p['confirmed']
   cls.enrollments.append(e)
  cls.group=cls.enrollments[0]['groupId'];assert len({e['groupId'] for e in cls.enrollments})==1
  status,bank,_=cls.admin.request('/api/admin/questions');assert status==200
  cls.bank={q['id']:q for q in bank};cls.runs=[]

 def expect(self,c,path,method='GET',body=None,code=200):
  status,data,_=c.request(path,method,body);self.assertEqual(code,status,(path,status,data));return data

 def complete(self,c,t):
  seen=set();answered=[]
  while t['status']=='InProgress':
   q=t['question'];self.assertNotIn(q['id'],seen);seen.add(q['id']);stored=self.bank[q['id']]
   command={'questionId':q['id'],'answer':stored['correctAnswer'],'requestId':str(uuid.uuid4()),'version':t['version']}
   answered.append({'id':q['id'],'rank':stored['rank'],'difficulty':stored['difficulty']})
   t=self.expect(c,'/api/student/tests/'+t['id']+'/answers','POST',command)
   self.assertEqual(t,self.expect(c,'/api/student/tests/'+t['id']+'/answers','POST',command))
   self.assertLessEqual(len(seen),20)
  self.assertEqual('Completed',t['status']);self.runs.append({'kind':t['kind'],'questions':len(seen),'score':t['result']['mathScore']})
  return t,answered

 def test_01_role_boundaries_and_public_catalog_metadata(self):
  self.expect(Client(),'/api/school/students/'+self.users[0]['id']+'/overview',code=401)
  self.expect(self.other,'/api/school/students/'+self.users[0]['id']+'/boards',code=403)
  self.expect(self.clients[0],'/api/school/management/overview',code=403)
  cohorts=self.expect(Client(),'/api/course-filters');self.assertTrue(cohorts);self.assertIn('minAge',cohorts[0])
  course=next(c for c in self.expect(Client(),'/api/courses') if c['id']==self.course['id'])
  for key in ['format','studyMode','weeklyLessons','purpose','minAge','maxAge','comparisonPrice','teacherId']:self.assertIn(key,course)
  self.assertEqual(400,course['comparisonPrice']);self.assertEqual(250,course['pricePerLesson'])

 def test_02_settings_concurrency_and_actual_reservation_duration(self):
  old=self.expect(self.admin,'/api/school/settings')
  try:
   body={'version':old['version'],'retakeDays':2,'reservationMinutes':9}
   with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
    codes=list(pool.map(lambda _:self.admin.request('/api/school/management/settings','PUT',body)[0],range(2)))
   self.assertEqual([204,409],sorted(codes))
   self.expect(self.clients[0],'/api/school/management/settings','PUT',body,403)
   current=self.expect(self.admin,'/api/school/settings')
   self.expect(self.admin,'/api/school/management/settings','PUT',{**current,'reservationMinutes':0},400)
   fresh=seed('duration'+self.run_id,1,50)[0];c=Client(fresh['token'])
   e=self.expect(c,'/api/student/enrollments','POST',{'courseId':self.course['id'],'slot':'Середа · 18:00','requestId':str(uuid.uuid4())})
   remaining=(datetime.fromisoformat(e['reservedUntil'])-datetime.now(timezone.utc)).total_seconds()
   self.assertGreater(remaining,510);self.assertLessEqual(remaining,541)
   self.expect(c,'/api/student/enrollments/'+e['id'],'DELETE',code=204)
  finally:
   now=self.expect(self.admin,'/api/school/settings');self.expect(self.admin,'/api/school/management/settings','PUT',{'version':now['version'],'retakeDays':old['retakeDays'],'reservationMinutes':old['reservationMinutes']},204)

 def test_03_level_up_has_five_higher_rank_questions_and_no_replay(self):
  c=self.clients[0];entry=self.expect(c,'/api/student/tests','POST',{'context':'starter'});entry,_=self.complete(c,entry)
  overview=self.expect(c,'/api/school/students/'+self.users[0]['id']+'/overview')
  self.assertIn(entry['id'],overview['challenges'])
  t=self.expect(c,'/api/school/tests/'+entry['id']+'/challenge','POST');same=self.expect(c,'/api/school/tests/'+entry['id']+'/challenge','POST');self.assertEqual(t['id'],same['id'])
  self.assertEqual(5,t['maximumQuestions']);self.assertEqual('LevelUp',t['kind'])
  completed,questions=self.complete(c,t);self.assertEqual(5,len(questions));self.assertEqual(1,len({q['rank'] for q in questions}))
  ranking=['Starter','Elementary','Intermediate','Advanced','Proficient','Master'];self.assertEqual(ranking[ranking.index(entry['result']['rank'])+1],questions[0]['rank'])
  self.assertEqual(completed['id'],self.expect(c,'/api/school/tests/'+entry['id']+'/challenge','POST')['id'])
  self.assertNotIn(entry['id'],self.expect(c,'/api/school/students/'+self.users[0]['id']+'/overview')['challenges'])
  self.expect(c,'/api/student/tests','POST',{'context':'starter'},409)
  promotion=self.expect(c,'/api/portal/notifications');self.assertTrue(any(x['title']=='Новий рівень знань' for x in promotion))

 def test_04_module_exit_gain_and_unicode_pdf_certificate(self):
  c=self.clients[1];uid=self.users[1]['id'];now=datetime.now(timezone.utc)
  command={'groupId':self.group,'title':'Контрольний модуль з базової математики','startsAt':(now-timedelta(days=70)).isoformat(),'endsAt':(now-timedelta(days=1)).isoformat()}
  self.expect(self.teacher,'/api/school/teacher/modules','POST',{**command,'endsAt':(now-timedelta(days=65)).isoformat()},400)
  self.expect(self.teacher,'/api/school/teacher/modules','POST',command,204)
  module=next(m for m in self.expect(self.teacher,'/api/school/teacher/overview')['modules'] if m['title']==command['title']);type(self).module=module
  self.expect(c,'/api/school/modules/'+module['id']+'/exit','POST',code=409)
  self.expect(self.other,'/api/school/modules/'+module['id']+'/exit','POST',code=403)
  self.expect(self.teacher,'/api/school/teacher/modules/'+module['id']+'/close','POST',code=204)
  t=self.expect(c,'/api/school/modules/'+module['id']+'/exit','POST');self.assertEqual('Exit',t['kind'])
  t,_=self.complete(c,t);self.assertEqual(50,t['result']['baselineScore']);self.assertEqual(t['result']['mathScore']-50,t['result']['gain'])
  overview=self.expect(c,'/api/school/students/'+uid+'/overview');cert=next(x for x in overview['certificates'] if x['testId']==t['id']);type(self).certificate=cert
  verified=self.expect(Client(),'/api/certificates/verify/'+cert['code']);self.assertTrue(verified['valid']);self.assertNotIn('studentName',verified)
  self.expect(Client(),'/api/certificates/verify/'+'0'*32,code=404)
  self.expect(self.other,'/api/school/certificates/'+cert['id']+'/pdf',code=403)
  request=urllib.request.Request(BASE+'/api/school/certificates/'+cert['id']+'/pdf',headers={'Authorization':'Bearer '+c.token})
  with urllib.request.urlopen(request,context=CONTEXT,timeout=30) as response:pdf=response.read();self.assertEqual('application/pdf',response.headers.get_content_type())
  from pypdf import PdfReader
  reader=PdfReader(io.BytesIO(pdf));self.assertEqual(1,len(reader.pages));text=reader.pages[0].extract_text()
  self.assertIn('СЕРТИФІКАТ',text);self.assertIn(cert['code'],text);self.assertIn(cert['studentName'],text);self.assertNotIn(cert['rank'].split()[0],text)
  (OUT/'certificate.pdf').write_bytes(pdf)
  self.expect(c,'/api/school/modules/'+module['id']+'/stay','POST',{'studentId':uid},204)

 def test_05_league_opt_in_pseudonyms_and_parental_consent(self):
  uid=self.users[1]['id'];c=self.clients[1];alias='Учень-'+self.run_id
  self.expect(c,'/api/school/students/'+uid+'/league','PUT',{'alias':alias,'optIn':True},204)
  board=self.expect(c,'/api/school/students/'+uid+'/boards');self.assertTrue(any(e['alias']==alias and e['isMe'] for e in board['entries']))
  self.assertNotIn(self.users[1]['email'],json.dumps(board));self.assertTrue(board['groups'])
  self.expect(self.other,'/api/school/students/'+uid+'/league','PUT',{'alias':'Сторонній','optIn':True},403)
  self.expect(self.child,'/api/school/students/'+self.child_id+'/league','PUT',{'alias':'Дитина','optIn':True},403)
  sql(f"UPDATE identity.users SET math_score=50 WHERE id='{self.child_id}';")
  self.expect(self.parent,'/api/school/students/'+self.child_id+'/league','PUT',{'alias':'Юний-'+self.run_id,'optIn':True},204)
  child_board=self.expect(self.child,'/api/school/students/'+self.child_id+'/boards');self.assertFalse(child_board['canEditLeague']);self.assertTrue(any(e['isMe'] for e in child_board['entries']))
  self.expect(self.parent,'/api/school/students/'+self.child_id+'/league','PUT',{'alias':'Юний-'+self.run_id,'optIn':False},204)
  self.assertFalse(any(e['isMe'] for e in self.expect(self.child,'/api/school/students/'+self.child_id+'/boards')['entries']))

 def history_lesson(self,days):
  lid=str(uuid.uuid4());uid=self.users[1]['id'];teacher=self.profile['id']
  sql(f"INSERT INTO learning.lessons(id,group_id,teacher_id,title,starts_at,duration_minutes,status,meeting_url,recording_url) VALUES('{lid}','{self.group}','{teacher}','Історичне тестове заняття',now()-interval '{days} days',60,'Completed','https://example.org/meeting','https://example.org/recording');INSERT INTO learning.attendance(id,lesson_id,student_id,present,marked_at) VALUES('{uuid.uuid4()}','{lid}','{uid}',true,now()-interval '{days} days');")
  return lid

 def test_06_reviews_require_four_visits_and_hidden_ratings_are_excluded(self):
  c=self.clients[1];uid=self.users[1]['id'];body={'teacherId':self.profile['id'],'rating':5,'text':'Синтетичний відгук для перевірки модерації.'}
  for days in [7,6,5]:self.history_lesson(days)
  self.expect(c,'/api/school/students/'+uid+'/reviews','PUT',body,400)
  type(self).history_id=self.history_lesson(4)
  self.expect(c,'/api/school/students/'+uid+'/reviews','PUT',body,204)
  options=self.expect(c,'/api/school/students/'+uid+'/reviews');review=next(x['review'] for x in options if x['id']==self.profile['id'])
  review_id=sql(f"SELECT id FROM learning.reviews WHERE student_id='{uid}' AND teacher_id='{self.profile['id']}';")
  before=self.expect(Client(),'/api/teachers/'+self.profile['id']+'/reviews');self.assertTrue(any(r['id']==review_id for r in before['entries']))
  self.expect(self.admin,'/api/school/management/reviews/'+review_id,'PUT',{'hidden':True,'reason':'Перевірка модерації.'},204)
  hidden=self.expect(Client(),'/api/teachers/'+self.profile['id']+'/reviews');self.assertFalse(any(r['id']==review_id for r in hidden['entries']));self.assertEqual(before['count']-1,hidden['count'])
  self.expect(c,'/api/school/students/'+uid+'/reviews','PUT',{**body,'rating':4},204)
  self.assertFalse(any(r['id']==review_id for r in self.expect(Client(),'/api/teachers/'+self.profile['id']+'/reviews')['entries']))
  self.expect(self.admin,'/api/school/management/reviews/'+review_id,'PUT',{'hidden':False,'reason':''},204)
  self.assertTrue(any(r['id']==review_id and r['rating']==4 for r in self.expect(Client(),'/api/teachers/'+self.profile['id']+'/reviews')['entries']))

 def test_07_automatic_regroup_is_replay_safe_and_keeps_only_past_old_lessons(self):
  c=self.clients[1];uid=self.users[1]['id'];now=datetime.now(timezone.utc)
  future=self.expect(self.teacher,'/api/teacher/lessons','POST',{'groupId':self.group,'title':'Майбутнє заняття старої групи','startsAt':(now+timedelta(days=6)).isoformat(),'durationMinutes':60,'meetingUrl':'https://example.org/future'})
  hw=self.expect(self.teacher,'/api/teacher/lessons/'+future['id']+'/homework','POST',{'title':'Майбутня робота старої групи','description':'Не повинна бути доступна після переходу.','dueAt':(now+timedelta(days=7)).isoformat()})
  path='/api/school/modules/'+self.module['id']+'/regroup';command={'studentId':uid,'slot':'Середа · 18:00'}
  self.expect(c,path,'POST',command,204);first=self.expect(c,'/api/student/enrollments');active=next(e for e in first if e['courseId']==self.course['id'] and e['status']=='Active')
  self.assertNotEqual(self.group,active['groupId']);self.assertEqual(250,active['priceSnapshot'])
  self.expect(c,path,'POST',command,204)
  self.assertEqual('1',sql(f"SELECT count(*) FROM groups.enrollments WHERE student_id='{uid}' AND course_id='{self.course['id']}' AND status='Active';"))
  old=self.expect(c,'/api/learning/students/'+uid);self.assertTrue(any(l['id']==self.history_id for l in old['lessons']));self.assertFalse(any(l['id']==future['id'] for l in old['lessons']))
  self.expect(c,'/api/learning/homework/'+hw['id']+'/submissions','POST',{'text':'Стороння майбутня робота.'},403)
  self.expect(self.admin,'/api/school/groups/transfer','POST',{'enrollmentId':active['id'],'targetGroupId':self.group},400)
  self.assertEqual('1',sql(f"SELECT count(*) FROM groups.enrollments WHERE student_id='{uid}' AND course_id='{self.course['id']}' AND status='Active';"))

 def test_08_individual_capacity_offline_lesson_late_fee_replay_and_waiver(self):
  body=dict(title='Індивідуальний очний '+self.run_id,description='Синтетичний очний курс.',context='starter',pricePerLesson=400,slots=['Субота · 12:00'],active=True,teacherId=self.profile['id'],format='Individual',studyMode='Offline',location='Демонстраційна аудиторія MathHub',weeklyLessons=1,purpose='Foundation',minAge=16,maxAge=100)
  course=self.expect(self.admin,'/api/management/courses','POST',body);groups=[]
  for c in self.clients[2:]:
   e=self.expect(c,'/api/student/enrollments','POST',{'courseId':course['id'],'slot':'Субота · 12:00','requestId':str(uuid.uuid4())});self.expect(c,'/api/student/enrollments/'+e['id']+'/payment','POST',{'requestId':str(uuid.uuid4())});groups.append(e['groupId'])
  self.assertEqual(2,len(set(groups)));c=self.clients[2];uid=self.users[2]['id'];now=datetime.now(timezone.utc)
  def lesson(hours):return self.expect(self.teacher,'/api/teacher/lessons','POST',{'groupId':groups[0],'title':'Індивідуальне заняття','startsAt':(now+timedelta(hours=hours)).isoformat(),'durationMinutes':60,'meetingUrl':''})
  early=lesson(13);self.assertEqual(body['location'],early['location']);self.assertEqual('Individual',early['format'])
  balance=self.expect(c,'/api/portal/students/'+uid+'/wallet')['balance']
  command={'studentId':uid,'requestId':str(uuid.uuid4())}
  self.expect(c,'/api/school/lessons/'+early['id']+'/change','POST',command,204)
  self.assertEqual(balance,self.expect(c,'/api/portal/students/'+uid+'/wallet')['balance'])
  late=lesson(6);command={'studentId':uid,'requestId':str(uuid.uuid4())};path='/api/school/lessons/'+late['id']+'/change'
  self.expect(c,path,'POST',command,204);self.expect(c,path,'POST',command,204)
  self.assertEqual(balance-400,self.expect(c,'/api/portal/students/'+uid+'/wallet')['balance'])
  charge=sql(f"SELECT id FROM billing.ledger WHERE student_id='{uid}' AND lesson_id='{late['id']}' AND kind='LateCancellation';");self.assertTrue(charge)
  self.expect(c,'/api/school/support/cancellations/'+charge+'/waive','POST',{'text':'Немає права'},403)
  self.expect(self.support,'/api/school/support/cancellations/'+charge+'/waive','POST',{'text':'Підтверджений синтетичний виняток.'},204)
  self.expect(self.support,'/api/school/support/cancellations/'+charge+'/waive','POST',{'text':'Повтор того самого винятку.'},204)
  self.assertEqual(balance,self.expect(c,'/api/portal/students/'+uid+'/wallet')['balance'])
  reschedule=lesson(3);command={'studentId':uid,'requestId':str(uuid.uuid4()),'newStartsAt':(now+timedelta(days=3)).isoformat()};path='/api/school/lessons/'+reschedule['id']+'/change'
  self.expect(c,path,'POST',command,204);self.expect(c,path,'POST',command,204)
  self.assertEqual('1',sql(f"SELECT count(*) FROM learning.lessons WHERE group_id='{groups[0]}' AND status='Scheduled';"))

 def test_09_course_owner_permissions_validation_and_price_snapshot(self):
  data={**self.course,'slots':['Середа · 18:00'],'pricePerLesson':275,'comparisonPrice':450};data={k:v for k,v in data.items() if k in ['title','description','context','pricePerLesson','slots','active','teacherId','format','studyMode','weeklyLessons','purpose','minAge','maxAge','comparisonPrice','location']}
  saved=self.expect(self.teacher,'/api/school/teacher/courses/'+self.course['id'],'PUT',data);self.assertEqual(275,saved['pricePerLesson'])
  self.assertEqual('250.00',sql(f"SELECT price_snapshot FROM groups.enrollments WHERE id='{self.enrollments[0]['id']}';"))
  self.expect(self.teacher,'/api/school/teacher/courses/'+self.course['id'],'PUT',{**data,'format':'Individual'},409)
  foreign=self.expect(self.admin,'/api/management/courses','POST',dict(title='Чужий курс '+self.run_id,description='Контроль прав.',context='starter',pricePerLesson=100,slots=['П’ятниця · 20:00'],active=True))
  self.expect(self.teacher,'/api/school/teacher/courses/'+foreign['id'],'PUT',data,403)
  self.expect(self.admin,'/api/management/courses','POST',{**data,'pricePerLesson':0},400)
  self.expect(self.admin,'/api/management/courses','POST',{**data,'studyMode':'Offline','location':''},400)

 def test_10_qualification_document_is_private_and_required_for_verification(self):
  u=seed('qualification'+self.run_id,1,50)[0];tid=str(uuid.uuid4())
  sql(f"UPDATE identity.users SET role='Teacher' WHERE id='{u['id']}';INSERT INTO learning.teachers(id,user_id,display_name,subject,bio,photo_path,is_placeholder,verified,active,qualification) VALUES('{tid}','{u['id']}','Синтетичний викладач','Математика','','',true,false,true,'');")
  teacher=Client(jwt(u['id'],'Teacher'))
  self.expect(self.admin,'/api/management/teachers/'+tid,'PUT',{'verified':True,'active':True,'qualification':'Без документа'},400)
  upload=self.expect(teacher,'/api/learning/files','POST',{'name':'synthetic-qualification.png','base64':base64.b64encode(PNG).decode()})
  self.expect(teacher,'/api/school/teacher/documents','POST',{'uploadId':upload['id'],'title':'Синтетичний документ для тесту'},204)
  document=next(d for d in self.expect(self.admin,'/api/school/management/overview')['documents'] if d['uploadId']==upload['id'])
  self.expect(self.clients[1],'/api/learning/files/'+upload['id'],code=403)
  self.expect(self.admin,'/api/learning/files/'+upload['id'])
  self.expect(self.admin,'/api/school/management/documents/'+document['id'],'PUT',{'accepted':True,'reason':'Перевірка функції на синтетичному документі.'},204)
  self.expect(teacher,'/api/teacher/overview')
  self.assertTrue(any(t['id']==tid for t in self.expect(Client(),'/api/teachers')))
  self.expect(self.admin,'/api/school/management/documents/'+document['id'],'PUT',{'accepted':False,'reason':'Тестове відкликання підтвердження.'},204)
  self.expect(teacher,'/api/teacher/overview',code=403)
  self.assertFalse(any(t['id']==tid for t in self.expect(Client(),'/api/teachers')))


 def test_11_admin_reserve_slot_manual_transfer_and_rank_assignment(self):
  cohorts=self.expect(Client(),'/api/course-filters');cohort=next(c for c in cohorts if c['minAge']<=26<=c['maxAge']);slot='Неділя · 16:00 '+self.run_id
  self.expect(self.admin,'/api/school/management/slots','POST',{'courseId':self.course['id'],'cohortDefinitionId':cohort['id'],'slot':slot,'teacherId':self.profile['id']},204)
  target=sql(f"SELECT id FROM groups.cohort_groups WHERE course_id='{self.course['id']}' AND slot='{slot}';")
  current=next(e for e in self.expect(self.clients[1],'/api/student/enrollments') if e['courseId']==self.course['id'] and e['status']=='Active')
  self.expect(self.admin,'/api/school/groups/transfer','POST',{'enrollmentId':current['id'],'targetGroupId':target},204)
  moved=next(e for e in self.expect(self.clients[1],'/api/student/enrollments') if e['courseId']==self.course['id'] and e['status']=='Active')
  self.assertEqual(target,moved['groupId']);self.assertEqual(250,moved['priceSnapshot'])
  self.assertEqual('t',sql(f"SELECT left_at IS NOT NULL FROM groups.enrollments WHERE id='{current['id']}';"))
  original=self.expect(self.teacher,'/api/school/teacher/overview')['teacher']
  command={'experience':original['experience'],'individualPrice':original['individualPrice'],'ranks':['M'],'slots':json.loads(original['availabilityJson'])}
  try:
   self.expect(self.admin,'/api/school/management/teachers/'+self.profile['id']+'/profile','PUT',command,204)
   self.assertEqual(['M'],next(t['ranks'] for t in self.expect(Client(),'/api/teachers') if t['id']==self.profile['id']))
   self.expect(self.teacher,'/api/school/teacher/profile','PUT',{**command,'ranks':['S']},204)
   self.assertEqual(['M'],next(t['ranks'] for t in self.expect(Client(),'/api/teachers') if t['id']==self.profile['id']))
  finally:
   self.expect(self.admin,'/api/school/management/teachers/'+self.profile['id']+'/profile','PUT',{**command,'ranks':json.loads(original['rankCodesJson'])},204)

 def test_12_balance_warning_precedes_first_lesson_and_access_recovers(self):
  user=seed('earlybalance'+self.run_id,1,50)[0];c=Client(user['token']);uid=user['id'];now=datetime.now(timezone.utc)
  course=self.expect(self.admin,'/api/management/courses','POST',dict(title='Попередження балансу '+self.run_id,description='Синтетична перевірка пільгового періоду.',context='starter',pricePerLesson=400,slots=['Субота · 09:00'],active=True,teacherId=self.profile['id'],format='Individual'))
  enrollment=self.expect(c,'/api/student/enrollments','POST',{'courseId':course['id'],'slot':'Субота · 09:00','requestId':str(uuid.uuid4())})
  self.expect(c,'/api/student/enrollments/'+enrollment['id']+'/payment','POST',{'requestId':str(uuid.uuid4())})
  lesson=self.expect(self.teacher,'/api/teacher/lessons','POST',{'groupId':enrollment['groupId'],'title':'Перше майбутнє заняття','startsAt':(now+timedelta(days=12)).isoformat(),'durationMinutes':60,'meetingUrl':'https://example.org/early-warning'})
  homework=self.expect(self.teacher,'/api/teacher/lessons/'+lesson['id']+'/homework','POST',{'title':'Матеріали до першого заняття','description':'Перевірка доступу до початку навчання.','dueAt':(now+timedelta(days=14)).isoformat()})
  # Controlled isolated fixture: funds spent elsewhere, before any attendance.
  sql(f"UPDATE identity.users SET balance=0,low_balance_since=NULL WHERE id='{uid}';")
  deadline=time.monotonic()+38
  while time.monotonic()<deadline:
   if sql(f"SELECT count(*) FROM notifications.notices WHERE user_id='{uid}' AND key LIKE 'balance-before:%';")!='0':break
   time.sleep(1)
  self.assertEqual('t',sql(f"SELECT low_balance_since IS NOT NULL FROM identity.users WHERE id='{uid}';"))
  self.assertNotEqual('0',sql(f"SELECT count(*) FROM notifications.notices WHERE user_id='{uid}' AND key LIKE 'balance-before:%';"))
  sql(f"UPDATE identity.users SET low_balance_since=now()-interval '7 days 1 minute' WHERE id='{uid}';")
  self.expect(c,'/api/learning/homework/'+homework['id']+'/submissions','POST',{'text':'Не має пройти після пільгового періоду.'},403)
  self.expect(c,'/api/portal/students/'+uid+'/wallet','POST',{'amount':400,'requestId':str(uuid.uuid4()),'scenario':'success'},204)
  self.expect(c,'/api/learning/homework/'+homework['id']+'/submissions','POST',{'text':'Доступ відновлено після поповнення.'})

 def test_13_certificate_maximum_length_names_keep_full_unicode_text(self):
  c=self.clients[1];cert=self.certificate;name='Ж'*100;title='Ш'*150
  sql(f"UPDATE assessment.certificates SET student_name='{name}',module_title='{title}' WHERE id='{cert['id']}';")
  try:
   request=urllib.request.Request(BASE+'/api/school/certificates/'+cert['id']+'/pdf',headers={'Authorization':'Bearer '+c.token})
   with urllib.request.urlopen(request,context=CONTEXT,timeout=30) as response:pdf=response.read()
   from pypdf import PdfReader
   text=PdfReader(io.BytesIO(pdf)).pages[0].extract_text().replace('\n','')
   self.assertIn(name,text);self.assertIn(title,text)
   (OUT/'certificate-long.pdf').write_bytes(pdf)
  finally:
   original_name=cert['studentName'].replace("'","''");original_title=cert['moduleTitle'].replace("'","''")
   sql(f"UPDATE assessment.certificates SET student_name='{original_name}',module_title='{original_title}' WHERE id='{cert['id']}';")

if __name__=='__main__':
 result=unittest.TextTestRunner(verbosity=2,resultclass=JsonResult).run(unittest.defaultTestLoader.loadTestsFromTestCase(FullSrs))
 (OUT/'full-api.json').write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'scope':'isolated synthetic Lab6 only','count':result.testsRun,'passed':result.testsRun-len(result.failures)-len(result.errors),'records':result.records,'assessmentRuns':FullSrs.runs},ensure_ascii=False,indent=2),encoding='utf-8')
 raise SystemExit(not result.wasSuccessful())
