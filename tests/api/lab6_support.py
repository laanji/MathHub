"""Helpers restricted to the isolated Lab6 DB. Never use production accounts."""
from pathlib import Path
import json,ssl,urllib.request,urllib.error,subprocess,os,uuid,hmac,hashlib,base64,time
ROOT=Path(__file__).resolve().parents[2]
LOCAL=ROOT/'.local/lab6'
RUNTIME=json.loads((LOCAL/'runtime.json').read_text(encoding='utf-8-sig'))
BASE=RUNTIME['baseUrl']
assert BASE=='https://localhost:5091'
assert RUNTIME['database'].startswith('mathhub_lab6_') and RUNTIME['database']!='mathhub'
def tls_context():
 # Several localhost certificates can coexist in Windows ROOT. Select the exact
 # already-trusted server certificate; never trust a certificate just because it was served.
 if os.name!='nt':return ssl.create_default_context()
 served=ssl.PEM_cert_to_DER_cert(ssl.get_server_certificate(('localhost',5091),timeout=10))
 trusted=any(kind=='x509_asn' and cert==served and (usage is True or '1.3.6.1.5.5.7.3.1' in usage) for cert,kind,usage in ssl.enum_certificates('ROOT'))
 if not trusted:raise ssl.SSLCertVerificationError('Lab6 localhost certificate is not trusted in Windows ROOT')
 context=ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
 context.load_verify_locations(cadata=ssl.DER_cert_to_PEM_cert(served))
 return context
CONTEXT=tls_context()
def sql(statement):
 cfg=json.loads((ROOT/'.local/appsettings.local.json').read_text(encoding='utf-8-sig'))
 env={**os.environ,'PGPASSWORD':cfg['Development']['DatabasePassword'],'PGCLIENTENCODING':'UTF8'}
 p=subprocess.run([str(ROOT/'.local/postgresql/pgsql/bin/psql.exe'),'-X','-q','-A','-t','-h','127.0.0.1','-p','55432','-U','mathhub','-d',RUNTIME['database'],'-v','ON_ERROR_STOP=1'],input=statement,text=True,encoding='utf-8',capture_output=True,env=env)
 if p.returncode:raise RuntimeError('Isolated test SQL failed: '+p.stderr[:500])
 return p.stdout.strip()
def jwt(uid,role):
 sid=str(uuid.uuid4());sql(f"INSERT INTO identity.auth_sessions(id,user_id,expires_at,revoked) VALUES ('{sid}','{uid}',now()+interval '2 hours',false);")
 def enc(d):return base64.urlsafe_b64encode(json.dumps(d,separators=(',',':')).encode()).rstrip(b'=')
 head=enc({'alg':'HS256','typ':'JWT'});body=enc({'sub':uid,'sid':sid,'role':role,'iss':'MathHub','aud':'MathHub.Web','iat':int(time.time()),'exp':int(time.time())+7200})
 sig=base64.urlsafe_b64encode(hmac.new(RUNTIME['jwtKey'].encode(),head+b'.'+body,hashlib.sha256).digest()).rstrip(b'=')
 return b'.'.join([head,body,sig]).decode()
class Client:
 def __init__(self,token=None):self.token=token
 def request(self,path,method='GET',body=None,headers=None,raw=None):
  h={'Content-Type':'application/json','Origin':BASE}
  if self.token:h['Authorization']='Bearer '+self.token
  h.update(headers or {})
  data=raw if raw is not None else None if body is None else json.dumps(body).encode()
  req=urllib.request.Request(BASE+path,data=data,method=method,headers=h)
  try:
   with urllib.request.urlopen(req,context=CONTEXT,timeout=45) as res:code=res.status;payload=res.read();rh=dict(res.headers)
  except urllib.error.HTTPError as e:code=e.code;payload=e.read();rh=dict(e.headers)
  try:content=json.loads(payload)
  except (ValueError,UnicodeDecodeError):content=payload.decode(errors='replace')
  return code,content,rh
def fixtures():return json.loads((LOCAL/'browser-fixtures.json').read_text(encoding='utf-8'))
def role_client(role):
 f=fixtures()['accounts'][role]
 uid=f.get('id') or sql("SELECT id FROM identity.users WHERE role='Administrator' LIMIT 1;")
 roles={'student':'Student','other':'Student','third':'Student','child':'Student','parent':'Parent','teacher':'Teacher','support':'Support','admin':'Administrator'}
 return Client(jwt(uid,roles[role]))
