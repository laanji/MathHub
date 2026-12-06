from pathlib import Path
import json,xml.etree.ElementTree as E,collections
R=Path(__file__).resolve().parents[2];L=R/'.local/lab6'
def coverage(path):
 root=E.parse(path).getroot();files={}
 for c in root.findall('.//class'):
  name=c.attrib['filename'].replace('\\','/')
  if '/src/' in name:name='src/'+name.split('/src/',1)[1]
  elif not name.startswith('src/'):name='src/'+name
  if name.endswith(('Designer.cs','ModelSnapshot.cs')) or '/obj/' in name or '/bin/' in name:continue
  dest=files.setdefault(name,{})
  for line in c.findall('./lines/line'):
   n=int(line.attrib['number']);dest[n]=max(dest.get(n,0),int(line.attrib['hits']))
 return root,files
unit_path=max((L/'unit').rglob('coverage.cobertura.xml'),key=lambda p:p.stat().st_mtime)
ur,u=coverage(unit_path);ar,a=coverage(L/'api.cobertura.xml')
combined={k:dict(v) for k,v in u.items()}
for file,lines in a.items():
 target=combined.setdefault(file,{})
 for n,h in lines.items():target[n]=max(target.get(n,0),h)
def stats(data):
 valid=sum(len(x) for x in data.values());hit=sum(sum(v>0 for v in x.values()) for x in data.values());return {'covered':hit,'valid':valid,'percent':round(100*hit/valid,2) if valid else 0}
def modules(data):
 result=collections.defaultdict(dict)
 for k,v in data.items():
  parts=k.split('/');module=('Modules/'+parts[2]) if parts[1]=='Modules' else parts[1]
  result[module][k]=v
 return {k:stats(v) for k,v in sorted(result.items())}
cov={'unit':stats(u),'api':stats(a),'combinedLines':stats(combined),'unitModules':modules(u),'apiModules':modules(a),'combinedModules':modules(combined),'unitBranches':{k:ur.attrib[k] for k in ['branches-covered','branches-valid','branch-rate']},'apiBranches':{k:ar.attrib[k] for k in ['branches-covered','branches-valid','branch-rate']},'method':'Union by repository-relative source file and line. Generated EF Designer/ModelSnapshot and bin/obj excluded; handwritten migrations retained. Branches from different collectors are not merged.'}
(L/'coverage-summary.json').write_text(json.dumps(cov,ensure_ascii=False,indent=2),encoding='utf-8')

print(json.dumps(cov,ensure_ascii=False,indent=2))
