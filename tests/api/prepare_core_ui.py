"""Private authenticated browser fixtures on isolated Lab6 DB only."""
import json,uuid
from lab6_support import Client,role_client,sql,LOCAL,RUNTIME
from test_transactions import seed
users=seed('coreui'+uuid.uuid4().hex[:8],3)
code,bank,_=role_client('admin').request('/api/admin/questions');assert code==200
bank={q['id']:q for q in bank}
for user in users:
 sql(f"UPDATE identity.users SET display_name='Перевірка Олексій Сергійович' WHERE id='{user['id']}';")
 c=Client(user['token']);code,t,_=c.request('/api/student/tests','POST',{'context':'starter'});assert code==200
 while t['question']['answerType']!='Numeric':
  code,t,_=c.request('/api/student/tests/'+t['id']+'/answers','POST',{'questionId':t['question']['id'],'answer':bank[t['question']['id']]['correctAnswer'],'requestId':str(uuid.uuid4()),'version':t['version']});assert code==200 and t['status']=='InProgress'
 user.update({'password':RUNTIME['adminPassword'],'testId':t['id'],'version':t['version'],'answer':bank[t['question']['id']]['correctAnswer']})
out=LOCAL.parent/'lab5-completion';out.mkdir(exist_ok=True)
(out/'ui-fixtures.json').write_text(json.dumps({'baseUrl':RUNTIME['baseUrl'],'admin':{'email':RUNTIME['adminEmail'],'password':RUNTIME['adminPassword']},'students':users},ensure_ascii=False),encoding='utf-8')
print('Three private numeric-question browser fixtures prepared; credentials not printed.')
