"""Local Lab5 acceptance scenarios. Creates uniquely named demo records; never deletes existing data.
Run from VS Code: python scripts/integration_check.py --root .
Uses local operator access only to read invitation/confirmation emails and the administrator credentials.
No passwords, tokens or private configuration are printed or written to the result artifact.
"""
import argparse, json, time, uuid, ssl, urllib.request, urllib.error, urllib.parse, http.cookiejar
from pathlib import Path
from datetime import datetime, timezone, timedelta

parser=argparse.ArgumentParser(); parser.add_argument('--root',default='.');parser.add_argument('--url',default='https://localhost:5081');parser.add_argument('--output',default='.local/lab5-check.json');parser.add_argument('--mail-dir',default='.local/mail');parser.add_argument('--operator-config',default='.local/appsettings.local.json');parser.add_argument('--prefix',default='lab5');args=parser.parse_args()
root=Path(args.root).resolve();base=args.url.rstrip('/')
assert urllib.parse.urlparse(base).hostname in ('localhost','127.0.0.1'),'Use a local test instance only'
cfg=json.loads((root/args.operator_config).read_text(encoding='utf-8-sig'))
# Windows trusts the local ASP.NET development certificate through the OS store.
def local_tls_context():
 if __import__('os').name!='nt':return ssl.create_default_context()
 address=urllib.parse.urlparse(base)
 served=ssl.PEM_cert_to_DER_cert(ssl.get_server_certificate((address.hostname,address.port or 443),timeout=10))
 trusted=any(kind=='x509_asn' and cert==served and (usage is True or '1.3.6.1.5.5.7.3.1' in usage) for cert,kind,usage in ssl.enum_certificates('ROOT'))
 if not trusted:return ssl.create_default_context()
 result=ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT);result.load_verify_locations(cadata=ssl.DER_cert_to_PEM_cert(served));return result
context=local_tls_context()
prefix=args.prefix+'.'+datetime.now(timezone.utc).strftime('%Y%m%d%H%M%S');password='MathHubCheck2026!';checks=[]
def check(name,condition=True):
 assert condition,name
 checks.append(name);print('PASS '+name,flush=True)
class Client:
 def __init__(self):
  self.token=None;self.id=None;self.cookies=http.cookiejar.CookieJar();self.opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=context),urllib.request.HTTPCookieProcessor(self.cookies))
 def call(self,path,method='GET',body=None,status=200):
  data=None if body is None else json.dumps(body).encode();headers={'Content-Type':'application/json','Origin':base}
  if self.token:headers['Authorization']='Bearer '+self.token
  for attempt in range(3):
   request=urllib.request.Request(base+'/api'+path,data=data,method=method,headers=headers)
   try:
    with self.opener.open(request,timeout=30) as r:code=r.status;raw=r.read()
   except urllib.error.HTTPError as e:code=e.code;raw=e.read()
   if code==429 and attempt<2:time.sleep(32);continue
   assert code==status,f'{method} {path}: expected {status}, received {code}: {raw[:600].decode(errors="replace")}'
   if not raw:return None
   try:return json.loads(raw)
   except (json.JSONDecodeError,UnicodeDecodeError):return raw
 def login(self,email,pw=password):
  self.token=self.call('/auth/login','POST',{'email':email,'password':pw})['accessToken'];self.id=self.call('/auth/me')['id'];return self
def mail(email,purpose):
 for f in sorted((root/args.mail_dir).glob('action-*.json'),key=lambda p:p.stat().st_mtime,reverse=True):
  d=json.loads(f.read_text(encoding='utf-8-sig'))
  if d.get('to')==email and d.get('purpose')==purpose:
   raw_link=f.read_text(encoding='utf-8-sig').split('"link": "',1)[1].split('"',1)[0]
   assert raw_link==d['link'] and raw_link.startswith((base+'/access?',base+'/#/access?')),'Local mail must provide a directly copyable full URL'
   assert not f.with_suffix('.txt').exists(),'Only JSON mail should be generated'
   return urllib.parse.parse_qs(d['link'].split('?')[1])['token'][0]
 raise AssertionError('Expected local action email not found')
def register(n,role='Student',birth='2000-01-01',parent=None):
 c=Client();email=f'{prefix}.{n}@example.test'
 result=c.call('/auth/register','POST',{'email':email,'password':password,'displayName':'Перевірка '+n,'birthDate':birth,'role':role,'parentEmail':parent,'consent':True})
 token=mail(email,'Verify');c.call('/auth/access','POST',{'token':token},204)
 c.call('/auth/access','POST',{'token':token},204) # Reopening verified email is harmless, including before parent approval.
 c.email=email;c.id=result['userId']
 if not result['requiresParent']:c.login(email)
 return c

admin=Client().login(cfg['Development']['AdminEmail'],cfg['Development']['AdminPassword'])
student=register('student');other=register('other');third=register('third')
check('Registration, email confirmation and authenticated sessions')
practice=Client().call('/practice');check('Guest practice provides five questions without answer keys',len(practice)==5 and all('correctAnswer' not in q for q in practice))
bank={q['id']:q['correctAnswer'] for q in admin.call('/admin/questions')}
for c in (student,other,third):
 t=c.call('/student/tests','POST',{'context':'starter'})
 while t['status']=='InProgress':
  cmd={'questionId':t['question']['id'],'answer':bank[t['question']['id']],'requestId':str(uuid.uuid4()),'version':t['version']}
  t=c.call('/student/tests/'+t['id']+'/answers','POST',cmd)
 check('Full diagnostic persisted for '+str((student,other,third).index(c)+1),t['status']=='Completed')
course=admin.call('/management/courses','POST',{'title':'Перевірка інтеграції '+prefix,'description':'Демонстраційний курс для автоматичної перевірки Лаб5.','context':'starter','pricePerLesson':250,'slots':['Субота · 11:00'],'active':True})
enrollments=[]
for c in (student,other,third):
 e=c.call('/student/enrollments','POST',{'courseId':course['id'],'slot':'Субота · 11:00','requestId':str(uuid.uuid4())});enrollments.append(e)
 c.call('/student/enrollments/'+e['id']+'/payment','POST',{'requestId':str(uuid.uuid4())})
check('Three students share a ready group',len({e['groupId'] for e in enrollments})==1)
check('Enrollment credits exactly one prepaid lesson',student.call('/portal/students/'+student.id+'/wallet')['balance']==250)
teacher_email=prefix+'.teacher@example.test'
admin.call('/management/invitations','POST',{'email':teacher_email,'displayName':'Перевірка викладача '+prefix,'subject':'Математика','profileId':None,'role':'Teacher'},204)
teacher=Client();teacher.call('/auth/access','POST',{'token':mail(teacher_email,'Invite'),'password':password},204);teacher.login(teacher_email)
profile=next(t for t in admin.call('/management/overview')['teachers'] if t['userId']==teacher.id)
teacher.call('/teacher/overview',status=403)
import base64
qualification_png=base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==')
qualification_upload=teacher.call('/learning/files','POST',{'name':'synthetic-qualification.png','base64':base64.b64encode(qualification_png).decode()})
teacher.call('/school/teacher/documents','POST',{'uploadId':qualification_upload['id'],'title':'Синтетичний документ для автоматичної перевірки'},204)
qualification_document=next(d for d in admin.call('/school/management/overview')['documents'] if d['uploadId']==qualification_upload['id'])
admin.call('/school/management/documents/'+qualification_document['id'],'PUT',{'accepted':True,'reason':'Автоматичний тест перевірки документа; не реальна кваліфікація.'},204)

admin.call('/management/teachers/'+profile['id'],'PUT',{'verified':True,'active':True,'qualification':'Тестова перевірка функції; не реальна кваліфікація.'},204)
admin.call('/management/groups/'+enrollments[0]['groupId']+'/teacher','PUT',{'teacherId':profile['id']},204)
check('Teacher invitation, verification gate and group assignment')
now=datetime.now(timezone.utc);start=(now-timedelta(minutes=1)).isoformat()
lesson_body={'groupId':enrollments[0]['groupId'],'title':'Інтегроване демонстраційне заняття','startsAt':start,'durationMinutes':60,'meetingUrl':'https://meet.google.com/'}
lesson=teacher.call('/teacher/lessons','POST',lesson_body)
teacher.call('/teacher/lessons','POST',lesson_body,status=409)
check('Schedule rejects overlapping lessons')
hw=teacher.call('/teacher/lessons/'+lesson['id']+'/homework','POST',{'title':'Перевірка розв’язку','description':'Поясніть, чому 2 + 2 = 4.','dueAt':(now+timedelta(days=1)).isoformat(),'materialUrl':'https://example.org/material'})
submission=student.call('/learning/homework/'+hw['id']+'/submissions','POST',{'text':'Дві пари одиниць разом утворюють чотири одиниці.'})
second=student.call('/learning/homework/'+hw['id']+'/submissions','POST',{'text':'Доповнений розв’язок.'})
teacher.call('/teacher/submissions/'+submission['id']+'/grade','PUT',{'grade':95,'feedback':'Добре пояснено.'},204)
overview=student.call('/learning/students/'+student.id)
check('Homework resubmissions, grading and feedback persist',len([s for s in overview['submissions'] if s['homeworkId']==hw['id']])==2 and any(s['grade']==95 for s in overview['submissions']))
other.call('/learning/students/'+student.id,status=403)
student.call('/management/overview',status=403)
check('Foreign student records and management access denied')
command={'studentId':student.id,'present':True}
teacher.call('/teacher/lessons/'+lesson['id']+'/attendance','POST',command,204)
teacher.call('/teacher/lessons/'+lesson['id']+'/attendance','POST',command,204)
wallet=student.call('/portal/students/'+student.id+'/wallet')
check('Attendance charges once and activates low balance reminder',wallet['balance']==0 and len([t for t in wallet['transactions'] if t['kind']=='Lesson'])==1 and wallet['lowBalanceSince'] is not None)
topup={'amount':1000,'scenario':'success','requestId':str(uuid.uuid4())}
student.call('/portal/students/'+student.id+'/wallet','POST',topup,204);student.call('/portal/students/'+student.id+'/wallet','POST',topup,204)
student.call('/portal/students/'+student.id+'/wallet','POST',{**topup,'amount':2000},status=400)
student.call('/portal/students/'+student.id+'/wallet','POST',{'amount':500,'scenario':'declined','requestId':str(uuid.uuid4())},status=400)
check('Wallet idempotence, payload conflict and declined payment',student.call('/portal/students/'+student.id+'/wallet')['balance']==1000)
teacher.call('/teacher/lessons/'+lesson['id']+'/recording','PUT',{'text':'https://example.org/recording'},204)
check('Recording visible to active student',student.call('/learning/students/'+student.id)['lessons'][0]['recordingUrl']=='https://example.org/recording')
teacher.call('/teacher/lessons/'+lesson['id']+'/cancel','POST',status=204);teacher.call('/teacher/lessons/'+lesson['id']+'/cancel','POST',status=204)
check('Teacher cancellation refunds exactly once',student.call('/portal/students/'+student.id+'/wallet')['balance']==1250)
score_before=student.call('/auth/me')['mathScore'];daily=student.call('/portal/daily');student.call('/portal/daily','POST',{'answer':daily['options'][0]});student.call('/portal/daily','POST',{'answer':daily['options'][0]})
check('Daily activity is once per day and does not change MathScore',student.call('/portal/daily')['streak']==1 and student.call('/auth/me')['mathScore']==score_before)
ticket=student.call('/portal/tickets','POST',{'subject':'Питання до перевірки','text':'Як переглянути результати?'})
support_email=prefix+'.support@example.test';admin.call('/management/invitations','POST',{'email':support_email,'displayName':'Перевірка підтримки','subject':'Підтримка','profileId':None,'role':'Support'},204)
support=Client();support.call('/auth/access','POST',{'token':mail(support_email,'Invite'),'password':password},204);support.login(support_email)
support.call('/portal/tickets/'+ticket['id']+'/reply','POST',{'text':'Відкрийте розділ Прогрес.','status':'Closed','priority':'Normal'},204)
support.call('/portal/support/users/'+student.id);support.call('/management/overview',status=403)
check('Support conversation, read-only profile and restricted management',student.call('/portal/tickets')['tickets'][0]['status']=='Closed')
check('Notifications persisted',len(student.call('/portal/notifications'))>=5)
token_before=student.token
student.call('/auth/forgot','POST',{'email':student.email});token=mail(student.email,'Reset');student.call('/auth/access','POST',{'token':token,'password':password+'2'},204)
student.call('/auth/me',status=401);student.call('/auth/access','POST',{'token':token,'password':password+'2'},status=400);student.login(student.email,password+'2')
check('One-use password reset revokes previous sessions')
student.call('/auth/password','POST',{'currentPassword':'incorrect','newPassword':password},status=400)
student.call('/auth/profile','PUT',{'displayName':'Перевірений навчальний акаунт'},204)
check('Profile updates and current-password validation')
check('Audit log populated',len(admin.call('/management/audit'))>10)
parent=register('parent','Parent');child=register('child','Student','2015-05-10',parent.email)
confirmation=parent.call('/dev/mail/'+child.id)
parent.call('/parent/children/'+child.id+'/confirm','POST',{'code':confirmation['code']},204);child.login(child.email)
child.call('/portal/students/'+child.id+'/wallet','POST',{'amount':500,'scenario':'success','requestId':str(uuid.uuid4())},status=403)
parent.call('/portal/students/'+child.id+'/wallet','POST',{'amount':500,'scenario':'success','requestId':str(uuid.uuid4())},204)
parent.call('/learning/students/'+child.id);other.call('/learning/students/'+child.id,status=403)
check('Parent confirmation, child payment restriction and parent access',parent.call('/portal/students/'+child.id+'/wallet')['balance']==500 and len(parent.call('/portal/notifications'))>0)
student.call('/portal/students/'+student.id+'/group-consent','POST',status=400)
check('Extended group matching rejects consent before seven-day waiting period')
import base64,io,zipfile
png=base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==')
upload=student.call('/learning/files','POST',{'name':'solution.png','base64':base64.b64encode(png).decode()})
assert student.call('/learning/files/'+upload['id'])==png
other.call('/learning/files/'+upload['id'],status=403)
student.call('/learning/files','POST',{'name':'fake.png','base64':base64.b64encode(b'<script>alert(1)</script>').decode()},status=400)
doc=io.BytesIO()
with zipfile.ZipFile(doc,'w') as z:
 z.writestr('[Content_Types].xml','<Types/>');z.writestr('word/document.xml','<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body/></w:document>')
student.call('/learning/files','POST',{'name':'solution.docx','base64':base64.b64encode(doc.getvalue()).decode()})
check('Private PNG/DOCX uploads, signature validation and foreign-file access')
# Preserve test history, remove demo course/teacher from the public catalogue.
admin.call('/management/courses/'+course['id'],'PUT',{'title':course['title'],'description':course['description'],'context':course['context'],'pricePerLesson':250,'slots':['Субота · 11:00'],'active':False})
admin.call('/management/teachers/'+profile['id'],'PUT',{'verified':False,'active':False,'qualification':'Тестовий профіль після завершення перевірки.'},204)
teacher.call('/teacher/overview',status=401)
check('Teacher deactivation revokes login while preserving history')
output=root/args.output;output.parent.mkdir(parents=True,exist_ok=True);output.write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'passed':checks,'count':len(checks)},ensure_ascii=False,indent=2),encoding='utf-8')
print('ALL PASSED: '+str(len(checks)),flush=True)
