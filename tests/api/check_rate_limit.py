"""Bounded auth-rate-limit probe; isolated origin only, unknown synthetic identity."""
import json
from datetime import datetime,timezone
from collections import Counter
from lab6_support import Client,LOCAL
codes=[];retry=[]
for i in range(25):
 code,_,headers=Client().request('/api/auth/login','POST',{'email':'unknown.rate@lab6.example.test','password':'Only-invalid-test!'})
 codes.append(code)
 if code==429:retry.append(next((v for k,v in headers.items() if k.lower()=='retry-after'),None))
result={'checkedAt':datetime.now(timezone.utc).isoformat(),'requests':25,'statuses':dict(Counter(codes)),'retryAfterPresent':bool(retry) and all(v is not None and float(v)>0 for v in retry),'scope':'Same local IP and current fixed window; confirms throttling, not an independent count of 20 fresh-window admissions.'}
(LOCAL/'rate-limit.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps(result,indent=2));assert set(codes)<={401,429} and 429 in codes and result['retryAfterPresent']
