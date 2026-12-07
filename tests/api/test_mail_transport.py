"""SMTP protocol + persistent outbox acceptance, loopback capture only.
Never uses Gmail settings or sends to an external SMTP server. Stops the guarded
Lab6 instance; run Start-Lab6.ps1 again afterwards to restore ordinary File mode.
"""
import socketserver,threading,subprocess,os,time,uuid,json,re,concurrent.futures
from pathlib import Path
from email.parser import BytesParser
from email import policy
from urllib.parse import urlparse,parse_qs
from datetime import datetime,timezone
from lab6_support import ROOT,LOCAL,RUNTIME,Client,sql,role_client

messages=[];attempts={};lock=threading.Lock();checks=[]
def check(name,condition):
 if not condition:raise AssertionError(name)
 checks.append(name);print('PASS '+name,flush=True)
def wait_for(fn,seconds=35):
 end=time.monotonic()+seconds
 while time.monotonic()<end:
  result=fn()
  if result:return result
  time.sleep(.2)
 raise AssertionError('Timed out waiting for controlled SMTP operation')
class SMTP(socketserver.StreamRequestHandler):
 def send(self,text):self.wfile.write((text+'\r\n').encode());self.wfile.flush()
 def handle(self):
  self.send('220 mathhub-loopback.test ESMTP')
  recipient=''
  while line:=self.rfile.readline():
   command=line.decode(errors='replace').strip();upper=command.upper()
   if upper.startswith(('EHLO','HELO')):
    self.send('250-mathhub-loopback.test');self.send('250 AUTH PLAIN')
   elif upper.startswith('AUTH PLAIN'):self.send('235 2.7.0 Accepted test credentials')
   elif upper.startswith('MAIL FROM:'):self.send('250 2.1.0 OK')
   elif upper.startswith('RCPT TO:'):
    recipient=command.split(':',1)[1].strip().strip('<>');self.send('250 2.1.5 OK')
   elif upper=='DATA':
    self.send('354 End with dot');raw=bytearray()
    while (part:=self.rfile.readline()) not in (b'.\r\n',b''):
     raw.extend(part[1:] if part.startswith(b'..') else part)
    msg=BytesParser(policy=policy.default).parsebytes(bytes(raw))
    with lock:
     attempts[recipient]=attempts.get(recipient,0)+1
     failed=recipient.startswith('retry.') and attempts[recipient]==1
     if not failed:messages.append({'to':recipient,'id':msg['Message-ID'].strip('<>').split('@')[0],'subject':str(msg['Subject']),'body':msg.get_body(preferencelist=('plain',)).get_content()})
    self.send('451 4.3.0 Deliberate transient test failure' if failed else '250 2.0.0 Captured locally')
   elif upper=='QUIT':self.send('221 Bye');return
   elif upper.startswith(('RSET','NOOP')):self.send('250 OK')
   else:self.send('502 Unsupported test command')
class Server(socketserver.ThreadingTCPServer):allow_reuse_address=True;daemon_threads=True

def request(client,path,method='GET',body=None,status=200):
 code,data,_=client.request(path,method,body)
 assert code==status,(path,code,status,str(data)[:180])
 return data
def captured(recipient,purpose=None):
 with lock:items=[m for m in messages if m['to']==recipient and (purpose is None or ('purpose='+purpose) in m['body'])]
 return items
def token(message):return parse_qs(urlparse(re.search(r'https://localhost:5091/access\?\S+',message['body']).group()).query)['token'][0]

if __name__=='__main__':
 output=LOCAL.parent/'lab5-completion';output.mkdir(exist_ok=True)
 process=None;server=Server(('127.0.0.1',0),SMTP)
 threading.Thread(target=server.serve_forever,daemon=True).start()
 env={**os.environ,'ASPNETCORE_ENVIRONMENT':'Development','Mail__Mode':'Smtp','Mail__Host':'127.0.0.1','Mail__Port':str(server.server_address[1]),'Mail__Security':'None','Mail__AllowInsecureLocal':'true','Mail__FromEmail':'mathhub-capture@example.test','Mail__FromName':'MathHub Test','Mail__UserName':'mathhub-test','Mail__Password':'synthetic-test-only'}
 cfg=json.loads((ROOT/'.local/appsettings.local.json').read_text(encoding='utf-8-sig'))
 env.update({'ConnectionStrings__MathHub':re.sub(r'(?i)Database=mathhub(?=;|$)','Database='+RUNTIME['database'],cfg['ConnectionStrings']['MathHub']), 'Jwt__Key':RUNTIME['jwtKey'],'LocalStorage__Root':RUNTIME['storageRoot'],'Site__PublicOrigin':RUNTIME['baseUrl'],'Development__AdminEmail':RUNTIME['adminEmail'],'Development__AdminPassword':RUNTIME['adminPassword']})
 dotnet=str(ROOT/'.local/dotnet/dotnet.exe');dll=str(LOCAL/'build/publish/MathHub.Api.dll')
 try:
  accepted=subprocess.run([dotnet,dll,'--mail-check','cli@example.test'],cwd=ROOT,env=env,capture_output=True,text=True,timeout=35)
  check('Real MailKit SMTP protocol delivers UTF-8 test message to loopback capture',accepted.returncode==0 and len(captured('cli@example.test'))==1)
  before=len(messages)
  refused=subprocess.run([dotnet,dll,'--mail-check','tls-required@example.test'],cwd=ROOT,env={**env,'Mail__Security':'StartTls'},capture_output=True,text=True,timeout=35)
  check('Required STARTTLS refuses a server without TLS; no DATA is transmitted',refused.returncode!=0 and len(messages)==before)
  stop=subprocess.run(['powershell.exe','-NoProfile','-ExecutionPolicy','Bypass','-File',str(ROOT/'scripts/lab6/Stop-Lab6.ps1')],capture_output=True,text=True,timeout=35)
  assert stop.returncode==0,'Cannot stop guarded isolated API'
  with (output/'smtp-api.log').open('w',encoding='utf-8') as log,(output/'smtp-api.error.log').open('w',encoding='utf-8') as err:
   process=subprocess.Popen([dotnet,dll,'--urls',RUNTIME['baseUrl'],'--contentRoot',str(ROOT/'src/MathHub.Api')],cwd=ROOT,env=env,stdout=log,stderr=err,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
   def healthy():
    try:return Client().request('/health')[0]==200
    except OSError:return False
   wait_for(healthy)
   guest=Client();admin=role_client('admin');suffix=uuid.uuid4().hex[:10]
   check('SMTP mode hides local mailbox UI',request(guest,'/api/config')['developmentMailbox'] is False)
   email='retry.'+suffix+'@example.test';password='CoreMail2026!'
   reg=request(guest,'/api/auth/register','POST',{'email':email,'password':password,'displayName':'Перевірка Пошти MathHub','birthDate':'2000-01-01','role':'Student','consent':True})
   delivered=wait_for(lambda:captured(email,'Verify'))[-1]
   row=sql(f"SELECT attempts,sent_at IS NOT NULL,length(body),coalesce(last_failure,'') FROM notifications.mail_outbox WHERE id='{delivered['id']}';").split('|')
   check('Registration mail persists, retries after 451, then marks sent and purges token body',row[:3]==['2','t','0'] and attempts[email]==2 and row[3]=='')
   request(guest,'/api/auth/access','POST',{'token':token(delivered)},204)
   login=request(guest,'/api/auth/login','POST',{'email':email,'password':password});logged=Client(login['accessToken'])
   check('Email verification sent over SMTP enables actual login',request(logged,'/api/auth/me')['id']==reg['userId'])
   def forgot(_):return guest.request('/api/auth/forgot','POST',{'email':email})[0]
   with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:codes=list(pool.map(forgot,range(2)))
   check('Concurrent password-reset requests serialize to one active token',codes==[200,200] and sql(f"SELECT count(*) FROM identity.account_tokens WHERE user_id='{reg['userId']}' AND purpose='Reset' AND NOT used;")=='1')
   latest_id=sql(f"SELECT id FROM identity.account_tokens WHERE user_id='{reg['userId']}' AND purpose='Reset' AND NOT used;").replace('-','')
   latest=wait_for(lambda:next((m for m in captured(email,'Reset') if m['id']==latest_id),None))
   request(guest,'/api/auth/access','POST',{'token':token(latest),'password':password+'2'},204)
   request(logged,'/api/auth/me',status=401)
   request(guest,'/api/auth/access','POST',{'token':token(latest),'password':password+'2'},400)
   request(guest,'/api/auth/login','POST',{'email':email,'password':password+'2'})
   check('SMTP reset is one-use, revokes old session and accepts new password',True)
   expired=str(uuid.uuid4());expired_to='expired.'+suffix+'@example.test'
   sql(f"INSERT INTO notifications.mail_outbox(id,user_id,purpose,recipient,subject,body,created_at,next_attempt_at,expires_at,attempts,cancelled) VALUES ('{expired}',NULL,'Verify','{expired_to}','Expiry test','Expired synthetic token',now(),now(),now()-interval '1 minute',0,false);")
   wait_for(lambda:sql(f"SELECT cancelled FROM notifications.mail_outbox WHERE id='{expired}';")=='t')
   check('Expired mail is cancelled and token body purged without sending',not captured(expired_to) and sql(f"SELECT length(body),attempts,last_failure FROM notifications.mail_outbox WHERE id='{expired}';")=='0|0|Expired')
   # Reset script regression is executed only in this isolated DB and ROLLED BACK.
   reset_source=(ROOT/'scripts/sql/reset-registered-accounts.sql').read_text(encoding='utf-8')
   reset_source=reset_source.replace(":'admin_email'","'"+RUNTIME['adminEmail']+"'").replace(":'email_filter'","'"+email+"'")
   assert reset_source.endswith('COMMIT;\n')
   reset_source=reset_source[:-len('COMMIT;\n')]+f"DO $$ BEGIN IF EXISTS(SELECT 1 FROM notifications.mail_outbox WHERE user_id='{reg['userId']}' OR recipient='{email}') THEN RAISE EXCEPTION 'Queued mail survived account reset'; END IF; END $$;\nROLLBACK;"
   sql(reset_source)
   check('Account-reset transaction removes selected queued mail and rollback preserves data',sql(f"SELECT count(*) FROM identity.users WHERE id='{reg['userId']}';")=='1')
   # Parent confirmation proves code delivery, not the development JSON endpoint.
   parent_email='parent.'+suffix+'@example.test';child_email='child.'+suffix+'@example.test'
   parent=request(guest,'/api/auth/register','POST',{'email':parent_email,'password':password,'displayName':'Перевірка Батьків MathHub','birthDate':'1985-01-01','role':'Parent','consent':True})
   parent_verify=wait_for(lambda:captured(parent_email,'Verify'))[-1]
   request(guest,'/api/auth/access','POST',{'token':token(parent_verify)},204)
   parent_login=request(guest,'/api/auth/login','POST',{'email':parent_email,'password':password});parent_client=Client(parent_login['accessToken'])
   child=request(guest,'/api/auth/register','POST',{'email':child_email,'password':password,'displayName':'Перевірка Дитини MathHub','birthDate':'2015-01-01','role':'Student','parentEmail':parent_email,'consent':True})
   child_verify=wait_for(lambda:captured(child_email,'Verify'))[-1]
   code_mail=wait_for(lambda:next((m for m in captured(parent_email) if 'батьків' in m['subject']),None))
   code=re.search(r'кодом (\d{6})',code_mail['body']).group(1)
   request(guest,'/api/auth/access','POST',{'token':token(child_verify)},204)
   request(parent_client,'/api/parent/children/'+child['userId']+'/confirm','POST',{'code':code},204)
   request(guest,'/api/auth/login','POST',{'email':child_email,'password':password})
   check('Child email and parent approval code delivered through SMTP enable child login',True)
   notice=str(uuid.uuid4())
   sql(f"INSERT INTO notifications.notices(id,user_id,key,title,body,read,email_delivered,created_at) VALUES ('{notice}','{reg['userId']}','smtp-check:{notice}','Перевірка сповіщення','Тест доставки з кабінету на пошту',false,false,now());")
   notice_message=wait_for(lambda:next((m for m in captured(email) if m['id']==notice.replace('-','')),None),45)
   check('Notification worker delivers persisted notice by SMTP and marks email delivered',sql(f"SELECT email_delivered FROM notifications.notices WHERE id='{notice}';")=='t' and 'Тест доставки' in notice_message['body'])
   status=request(admin,'/api/management/mail')
   check('Administrator sees delivery counts without SMTP credentials',status['mode']=='Smtp' and status['sent']>=4 and not {'password','userName','host'}&set(status))
 finally:
  if process is not None:
   process.terminate()
   try:process.wait(timeout=10)
   except subprocess.TimeoutExpired:process.kill();process.wait(timeout=10)
  server.shutdown();server.server_close()
  (output/'mail-transport.json').write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'transport':'real MailKit SMTP against loopback capture; no external recipients','checksPassed':len(checks),'checks':checks,'externalGmailInbox':'Separately confirmed by user screenshot on 2026-12-06; not this harness'},ensure_ascii=False,indent=2),encoding='utf-8')
 print('ALL PASSED: '+str(len(checks)),flush=True)
