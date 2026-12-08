"""Private browser fixtures from the latest synthetic full-SRS acceptance run."""
from lab6_support import sql,fixtures,RUNTIME,LOCAL
from pathlib import Path
import json
out=LOCAL.parent/'srs-completion';out.mkdir(exist_ok=True)
certificate=json.loads(sql("SELECT row_to_json(c) FROM assessment.certificates c WHERE module_title LIKE 'Контрольний модуль %' ORDER BY issued_at DESC LIMIT 1;"))
student=json.loads(sql(f"SELECT json_build_object('id',id,'email',email) FROM identity.users WHERE id='{certificate['student_id']}';"))
student['password']=RUNTIME['adminPassword']
teacher=json.loads(sql(f"SELECT json_build_object('id',u.id,'email',u.email) FROM assessment.tests test JOIN learning.modules m ON m.id=test.module_id JOIN groups.cohort_groups g ON g.id=m.group_id JOIN learning.teachers t ON t.id=g.teacher_id JOIN identity.users u ON u.id=t.user_id WHERE test.id='{certificate['test_id']}';"))
teacher['password']=RUNTIME['adminPassword']
f=fixtures();data={'baseUrl':RUNTIME['baseUrl'],'admin':f['accounts']['admin'],'teacher':teacher,'parent':f['accounts']['parent'],'child':f['accounts']['child'],'support':f['accounts']['support'],'student':student,'certificate':{'id':certificate['id'],'code':certificate['code']}}
pending=json.loads(sql("SELECT json_build_object('id',u.id,'email',u.email) FROM identity.users u JOIN learning.teachers t ON t.user_id=u.id WHERE u.email LIKE 'qualification%@lab6.example.test' AND NOT t.verified ORDER BY u.email DESC LIMIT 1;"))
if pending:pending['password']=RUNTIME['adminPassword'];data['pendingTeacher']=pending
(out/'ui-fixtures.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
print('Synthetic browser fixtures written privately; credentials not printed.')
