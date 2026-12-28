"""Check the exact Git index or HEAD. Report only filenames and finding types."""
from pathlib import Path, PurePosixPath
import os, re, subprocess, sys, ipaddress

def git(*args):
    return subprocess.check_output(['git',*args])

patterns={
    'credential':rb'(?i)(?:gh[pousr]_|github_pat_|xox[bpa]-|sk-[a-z]*-?)[-_0-9A-Za-z]{18,}',
    'private key':rb'-----BEGIN (?:[A-Z ]+ )?PRIVATE KEY-----',
    'full invitation':rb'RS[0-9]-[0-9A-Za-z_-]{30,}',
    'local path':rb'(?i)(?:[a-z]:[\\/](?:[a-z0-9_. -]{2,})[\\/]|/[Hh]ome/[^/\s]+/|/[Uu]sers/[^/\s]+/)',
    'cloud credential':rb'(?i)(?:AKIA|ASIA)[A-Z0-9]{16}\b',
    'secret assignment':rb'(?i)(?:password|token|sessionid|cookie|api[_-]?key|network_secret|client_secret)\s*[:=]\s*["\x27][\w.+/:=!@-]{10,}["\x27]',
    'embedded credentials':rb'https?://[^/\s]{1,64}:[^/\s]{1,128}@',
    'personal email':rb'(?i)\b[a-z0-9._+-]+@(?!(?:users\.noreply\.github\.com|example\.(?:org|com))\b)[a-z0-9.-]+\.[a-z]{2,}\b'
}
roots={'.gitignore','.gitattributes','LICENSE','README.md','第三方说明.txt'}
allowed_files=roots|{'CLAUDE.md','.claude/settings.json'}
folders={'src':{'.cs','.manifest'},'tools':{'.cs','.ps1','.py'},'licenses':{'.txt'},
         'docs':{'.md'},'tests':{'.cs','.py','.ps1','.java'}}
failures=[]

def private_values():
    for key in ['COMPUTERNAME','USERPROFILE','APPDATA','LOCALAPPDATA','USERNAME']:
        text = os.environ.get(key,'')
        if len(text)>=4 and text.lower() not in {'user','administrator','admin','runner','public','default','root','test'}:
            yield text

def check(name,blob,binary=False):
    for value in private_values():
        for encoding in ['utf-8','utf-16le']:
            if value.encode(encoding).lower() in blob.lower():
                failures.append((name,'local machine or profile marker'))
                break
    if binary:
        for encoding in ['utf-8','utf-16le']:
            for text in ['.pdb','sandbox.flag','Redstone.LabMode','room.key']:
                if text.encode(encoding) in blob:
                    failures.append((name,'debug or test marker'))
        return
    if b'\0' in blob or len(blob)>512*1024:
        failures.append((name,'non-source data'))
        return
    blob.decode('utf-8')
    if name.startswith('licenses/'): return
    for label,pattern in patterns.items():
        if re.search(pattern,blob): failures.append((name,label))
    for hit in re.findall(rb'(?<![\w.])(?:[0-9]{1,3}\.){3}[0-9]{1,3}(?![\w.])',blob):
        try: ip=ipaddress.IPv4Address(hit.decode('ascii'))
        except ValueError: continue
        if ip.is_global and hit!=b'4.0.0.0': failures.append((name,'unexpected public IP'))
    if re.search(rb'(?<![A-Za-z0-9+/])[A-Za-z0-9+/]{200,}={0,2}',blob):
        failures.append((name,'embedded long opaque data'))

def main():
    head='--head' in sys.argv
    raw=git('ls-tree','-rz','HEAD') if head else git('ls-files','-sz')
    entries=raw.strip(b'\0').split(b'\0')
    if not raw: raise SystemExit('No files')
    seen=set()
    for item in entries:
        attrs,path=item.split(b'\t',1)
        name=path.decode('utf-8')
        seen.add(name)
        p=PurePosixPath(name)
        if attrs.split()[0]!=b'100644' or not (name in allowed_files or len(p.parts)==2 and p.suffix in folders.get(p.parts[0],{})):
            failures.append((name,'path not permitted'))
        check(name,git('show',('HEAD:' if head else ':')+name))
    if not roots.issubset(seen): failures.append(('root','missing required notices'))
    if head:
        authors=git('log','--format=%ae%n%ce','HEAD').decode().splitlines()
        if not all(email.endswith('@users.noreply.github.com') for email in authors):
            failures.append(('commits','non-noreply sender'))
    if '--exe' in sys.argv:
        exe=Path(sys.argv[sys.argv.index('--exe')+1])
        check('EXE',exe.read_bytes(),True)
    if failures:
        for name,why in sorted(set(failures)): print('CHECK',name,why)
        raise SystemExit(1)
    print('PASS',len(seen),'tracked source, test and notice files in',('HEAD' if head else 'index'))
    if '--exe' in sys.argv:print('PASS release wrapper local markers and debug data')

if __name__=='__main__':main()
