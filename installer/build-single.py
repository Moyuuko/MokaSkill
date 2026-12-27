from pathlib import Path
import re,zipfile,subprocess,os
root=Path(__file__).resolve().parent
out=root.parent/'dist'/'MokaSkill_Setup_v1.3.6.1.exe'
zipname=root/'build'/'payload.zip'
with zipfile.ZipFile(zipname,'w',zipfile.ZIP_DEFLATED) as z:
 for line in (root/'MokaSkillSetup.iss').read_text('utf-8-sig').splitlines():
  if not line.startswith('Source:'): continue
  src,dest=re.search(r'Source: "([^"]+)"; DestDir: "\{app\}([^"]*)"',line).groups()
  rename=re.search(r'DestName: "([^"]+)"',line)
  files=list(root.glob(src))
  assert files,src
  for f in files:z.write(f,Path(dest.lstrip('\\'))/(rename[1] if rename else f.name))
csc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
subprocess.run([csc,'/nologo','/target:winexe','/codepage:65001','/r:System.IO.Compression.dll','/resource:'+str(zipname)+',payload','/out:'+str(out),root/'Setup.cs'],check=True)
subprocess.run([out,'--self-test'],check=True)
print('PASS',out,out.stat().st_size)