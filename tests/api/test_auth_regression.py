"""Regression checks for the session/account JOIN and authentication boundaries."""
import unittest,json,uuid,time,base64,hmac,hashlib
from datetime import datetime,timezone
from lab6_support import Client,LOCAL,RUNTIME,sql
from test_transactions import seed
from test_components import JsonResult
def payload(token):return json.loads(base64.urlsafe_b64decode(token.split('.')[1]+'=='))
def replace_payload(token,changes,sign=True):
 head,body,sig=token.split('.');d=payload(token);d.update(changes);body=base64.urlsafe_b64encode(json.dumps(d,separators=(',',':')).encode()).rstrip(b'=').decode()
 if sign:sig=base64.urlsafe_b64encode(hmac.new(RUNTIME['jwtKey'].encode(),(head+'.'+body).encode(),hashlib.sha256).digest()).rstrip(b'=').decode()
 return head+'.'+body+'.'+sig
class AuthRegression(unittest.TestCase):
 @classmethod
 def setUpClass(cls):cls.users=seed('auth'+uuid.uuid4().hex[:8],8)
 def test_01_valid_session_and_active_account_accepted(self):self.assertEqual(200,Client(self.users[0]['token']).request('/api/auth/me')[0])
 def test_02_revoked_session_denied(self):
  token=self.users[1]['token'];sid=payload(token)['sid'];sql(f"UPDATE identity.auth_sessions SET revoked=true WHERE id='{sid}';");self.assertEqual(401,Client(token).request('/api/auth/me')[0])
 def test_03_expired_database_session_denied(self):
  token=self.users[2]['token'];sid=payload(token)['sid'];sql(f"UPDATE identity.auth_sessions SET expires_at=now()-interval '1 minute' WHERE id='{sid}';");self.assertEqual(401,Client(token).request('/api/auth/me')[0])
 def test_04_inactive_account_denied(self):
  u=self.users[3];sql(f"UPDATE identity.users SET is_active=false WHERE id='{u['id']}';")
  try:self.assertEqual(401,Client(u['token']).request('/api/auth/me')[0])
  finally:sql(f"UPDATE identity.users SET is_active=true WHERE id='{u['id']}';")
 def test_05_tampered_privileged_role_denied(self):self.assertEqual(401,Client(replace_payload(self.users[4]['token'],{'role':'Administrator'},False)).request('/api/management/overview')[0])
 def test_06_wrong_issuer_and_expired_jwt_denied(self):
  token=self.users[5]['token'];self.assertEqual(401,Client(replace_payload(token,{'iss':'NotMathHub'})).request('/api/auth/me')[0]);self.assertEqual(401,Client(replace_payload(token,{'exp':int(time.time())-120})).request('/api/auth/me')[0])
 def test_07_refresh_rotation_and_reuse_revoke_session(self):
  c=Client();code,d,h=c.request('/api/auth/login','POST',{'email':self.users[6]['email'],'password':RUNTIME['adminPassword']});self.assertEqual(200,code);cookie=h['Set-Cookie'];self.assertIn('httponly',cookie.lower());self.assertIn('secure',cookie.lower());self.assertIn('samesite=strict',cookie.lower());old=cookie.split(';')[0]
  code,d,h=c.request('/api/auth/refresh','POST',headers={'Cookie':old});self.assertEqual(200,code);fresh=d['accessToken'];self.assertNotEqual(old,h['Set-Cookie'].split(';')[0]);self.assertEqual(401,c.request('/api/auth/refresh','POST',headers={'Cookie':old})[0]);self.assertEqual(401,Client(fresh).request('/api/auth/me')[0])
 def test_08_five_failed_passwords_lock_account(self):
  u=self.users[7]
  for _ in range(5):self.assertEqual(401,Client().request('/api/auth/login','POST',{'email':u['email'],'password':'Incorrect-Only-Test!'})[0])
  self.assertEqual('t',sql(f"SELECT locked_until>now() FROM identity.users WHERE id='{u['id']}';"))
if __name__=='__main__':
 result=unittest.TextTestRunner(verbosity=2,resultclass=JsonResult).run(unittest.defaultTestLoader.loadTestsFromTestCase(AuthRegression));(LOCAL/'auth-regression.json').write_text(json.dumps({'checkedAt':datetime.now(timezone.utc).isoformat(),'count':result.testsRun,'passed':result.testsRun-len(result.failures)-len(result.errors),'records':result.records},ensure_ascii=False,indent=2),encoding='utf-8');raise SystemExit(not result.wasSuccessful())
