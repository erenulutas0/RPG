# LIST-6 task 87: writes Server/tests/Golden/wire-fields.txt from the history of Server/src/Contracts.
#   python Server/tools/wire-fields.py Server/tests/Golden/wire-fields.txt [repository]
# A new contracts commit adds its section; WireHistoryTests then holds every later contract to it.
import subprocess, re, sys
repo=sys.argv[2] if len(sys.argv) > 2 else '.'
commits=subprocess.run(['git','-C',repo,'-c','core.abbrev=8','log','--reverse','--format=%h %s','HEAD','--','Server/src/Contracts'],capture_output=True,text=True,encoding='utf-8').stdout.strip().split('\n')
out=['# The wire objects as each version of the contracts held them (LIST-6 task 87): one section a commit that changed',
     '# Server/src/Contracts, oldest first; "Type.field type" a line. A phone built at a version sends and reads these fields;',
     '# WireHistoryTests holds today\'s contracts to them. Made by reading each commit\'s Contracts sources (git show).']
for line in commits:
    h, subject = line.split(' ',1)
    files=subprocess.run(['git','-C',repo,'ls-tree','-r','--name-only',h,'Server/src/Contracts'],capture_output=True,text=True).stdout.split()
    fields=[]
    for f in files:
        if not f.endswith('.cs'): continue
        src=subprocess.run(['git','-C',repo,'show',f'{h}:{f}'],capture_output=True,text=True,encoding='utf-8').stdout
        cls=None; depth=0; clsdepth=-1; opened=False
        for raw in src.split('\n'):
            s=raw.split('//')[0]
            m=re.search(r'\bpublic\s+(?:sealed\s+)?class\s+(\w+)',s)
            if m:
                cls=m.group(1); clsdepth=depth; opened=False
            fm=re.match(r'\s*public\s+(?!static|const|sealed|class|override|readonly)([\w\[\]<>,\. ]+?)\s+(\w+)\s*(=|;)',s)
            if fm and cls and '(' not in s.split('=')[0]:
                fields.append(f'{cls}.{fm.group(2)} {fm.group(1).strip()}')
            depth+=s.count('{')-s.count('}')
            if cls and depth>clsdepth: opened=True
            if cls and opened and depth<=clsdepth: cls=None
    out.append(f'## {h} {subject[:100]}')
    out.extend(sorted(set(fields)))
open(sys.argv[1],'w',encoding='utf-8',newline='\n').write('\n'.join(out)+'\n')
print(len(commits),'versions')
