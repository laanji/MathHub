"""NFR-16 scope from Lab1 p.16: assessment/group domain rules and matching strategy.
Reads a recorded unit Cobertura run; does not execute or replace tests.
"""
from pathlib import Path
import xml.etree.ElementTree as E,json,hashlib
ROOT=Path(__file__).resolve().parents[2];LOCAL=ROOT/'.local/lab6'
coverage=max((LOCAL/'unit').rglob('coverage.cobertura.xml'),key=lambda p:p.stat().st_mtime)
source_files=sorted([*ROOT.glob('src/Modules/Assessment/Domain/*.cs'),*ROOT.glob('src/Modules/Groups/Domain/*.cs'),ROOT/'src/Modules/Groups/Application/IGroupMatchingStrategy.cs'])
expected={p.relative_to(ROOT).as_posix():p for p in source_files};lines={name:{} for name in expected}
for item in E.parse(coverage).getroot().findall('.//class'):
 name=item.attrib['filename'].replace('\\','/')
 if '/src/' in name:name='src/'+name.split('/src/',1)[1]
 elif not name.startswith('src/'):name='src/'+name
 if name not in lines:continue
 for line in item.findall('./lines/line'):
  n=int(line.attrib['number']);lines[name][n]=max(lines[name].get(n,0),int(line.attrib['hits']))
def stats(values):
 total=sum(len(x) for x in values);covered=sum(sum(hit>0 for hit in x.values()) for x in values)
 return {'covered':covered,'valid':total,'percent':round(100*covered/total,2) if total else None}
result={'requirement':'NFR-16, Lab1 section 4.4, p.16','scope':'All production C# files in Assessment/Domain and Groups/Domain plus IGroupMatchingStrategy.cs (contains DeltaMatchingStrategy). Infrastructure/API/EF migrations excluded only from this separately declared domain scope, not from broad coverage.','coverageSourceSha256':hashlib.sha256(coverage.read_bytes()).hexdigest(),'thresholdPercent':70,'unit':stats(lines.values()),'groups':{},'files':{name:{**stats([data]),'sourceSha256':hashlib.sha256(expected[name].read_bytes().replace(b'\r\n',b'\n')).hexdigest(),'instrumentedLines':bool(data)} for name,data in lines.items()},'interpretation':'Unit coverage of the named domain rules; does not establish unit coverage of all application services or functional completeness. An interface-only file can have no instrumented executable lines.'}
for group,prefix in [('Assessment domain','src/Modules/Assessment/Domain/'),('Groups domain and matching','src/Modules/Groups/')]:
 result['groups'][group]=stats([data for name,data in lines.items() if name.startswith(prefix)])
assert result['unit']['valid']>0
(LOCAL/'business-coverage.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False,indent=2))
