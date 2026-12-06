import json,sys,runpy
from pathlib import Path
r=Path(__file__).resolve().parents[2];sys.path.insert(0,str(r))
runtime=json.loads((r/'.local/lab6/runtime.json').read_text(encoding='utf-8-sig'))
assert runtime['baseUrl']=='https://localhost:5091' and runtime['database'].startswith('mathhub_lab6_')
(r/'.local/lab6/operator.json').write_text(json.dumps({'Development':{'AdminEmail':runtime['adminEmail'],'AdminPassword':runtime['adminPassword']}}),encoding='utf-8')
sys.argv=['integration_check.py','--root',str(r),'--url',runtime['baseUrl'],'--mail-dir','.local/lab6/mail','--operator-config','.local/lab6/operator.json','--prefix','lab6','--output','.local/lab6/integration.json']
n=runpy.run_path(str(r/'scripts/integration_check.py'))
fixtures={'baseUrl':runtime['baseUrl'],'accounts':{}}
for role in ['student','other','third','teacher','parent','child','support']:
 c=n[role];fixtures['accounts'][role]={'email':c.email if hasattr(c,'email') else n[role+'_email'],'password':n['password']+('2' if role=='student' else ''),'id':c.id}
fixtures['accounts']['admin']={'email':runtime['adminEmail'],'password':runtime['adminPassword']}
admin=n['admin'];course=n['course'];profile=n['profile'];teacher=n['teacher'];student=n['student']
admin.call('/management/courses/'+course['id'],'PUT',{'title':'Математика — демонстрація Лаб6','description':'Ізольований навчальний сценарій для перевірки розкладу, ДЗ і балансу.','context':'starter','pricePerLesson':250,'slots':['Субота · 11:00'],'active':True})
admin.call('/management/teachers/'+profile['id'],'PUT',{'verified':True,'active':True,'qualification':'Тестовий профіль, створений лише в окремій БД Лаб6.'},204)
teacher.login(fixtures['accounts']['teacher']['email'])
from datetime import datetime,timezone,timedelta
lesson=teacher.call('/teacher/lessons','POST',{'groupId':n['enrollments'][0]['groupId'],'title':'Рівняння: пояснення і практика','startsAt':(datetime.now(timezone.utc)-timedelta(minutes=1)).isoformat(),'durationMinutes':60,'meetingUrl':'https://meet.google.com/'})
hw=teacher.call('/teacher/lessons/'+lesson['id']+'/homework','POST',{'title':'Розв’язання лінійного рівняння','description':'Розв’яжіть 3x + 6 = 42. Поясніть кожну дію.','dueAt':(datetime.now(timezone.utc)+timedelta(days=1)).isoformat(),'materialUrl':'https://example.org/math'})
submission=student.call('/learning/homework/'+hw['id']+'/submissions','POST',{'text':'3x = 36; x = 12. Перевірка: 3 × 12 + 6 = 42.'})
teacher.call('/teacher/submissions/'+submission['id']+'/grade','PUT',{'grade':100,'feedback':'Розв’язок і перевірка правильні.'},204)
fixtures.update({'courseId':course['id'],'groupId':n['enrollments'][0]['groupId'],'lessonId':lesson['id'],'homeworkId':hw['id']})
(r/'.local/lab6/browser-fixtures.json').write_text(json.dumps(fixtures,ensure_ascii=False,indent=2),encoding='utf-8')
print('Browser fixtures prepared in the isolated Lab6 database. No credentials printed.')
