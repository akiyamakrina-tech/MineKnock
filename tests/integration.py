"""Local test peers using real, pinned EasyTier cores. All routes are loopback-only."""
import argparse, concurrent.futures, json, os, secrets, socket, socketserver, struct
import subprocess as sp, tempfile, threading, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def until(test, label, timeout=45):
    limit=time.monotonic()+timeout
    while time.monotonic()<limit:
        result=test()
        if result:
            return result
        time.sleep(.13)
    raise AssertionError(label)

def ports(count):
    pool=[socket.socket() for _ in range(count)]
    try:
        for s in pool: s.bind(('127.0.0.1',0))
        return [s.getsockname()[1] for s in pool]
    finally:
        for s in pool: s.close()

def encode(i):
    return bytes([i]) if i<128 else bytes([128|(i&127)])+encode(i>>7)

def exact(s,size):
    buf=bytearray()
    while len(buf)<size:
        block=s.recv(size-len(buf))
        if not block: raise EOFError()
        buf.extend(block)
    return bytes(buf)

class Handler(socketserver.BaseRequestHandler):
    def handle(self):
        s=self.request
        s.settimeout(35)
        try:
            first=exact(s,1)
            if first==b'@':
                n=struct.unpack('>I',exact(s,4))[0]
                if n>2**21: return
                s.sendall(self.server.label+exact(s,n))
                while True: s.sendall(exact(s,1))
            else:
                head=exact(s,first[0])
                if head[0]!=0 or head[-1]!=1 or exact(s,2)!=b'\x01\0': return
                obj=dict(description={'text':'PRIVATE-SAVE-CANARY'},players={'online':1,'max':8},
                         version={'name':self.server.version,'protocol':567})
                body=json.dumps(obj).encode()
                packet=b'\0'+encode(len(body))+body
                s.sendall(encode(len(packet))+packet)
        except (OSError,EOFError): pass

class Game(socketserver.ThreadingTCPServer):
    daemon_threads=True
    def __init__(self,label,version):
        super().__init__(('127.0.0.1',0),Handler)
        self.label=label.encode('ascii')
        self.version=version
        self.port=self.server_address[1]
        threading.Thread(target=self.serve_forever,daemon=True).start()
    def close(self):
        self.shutdown()
        self.server_close()

def exchange(address,label,size=131072,hold=False):
    s=socket.create_connection(('127.0.0.1',int(address.split(':')[1])),10)
    try:
        s.settimeout(12)
        data=secrets.token_bytes(size)
        s.sendall(b'@'+struct.pack('>I',size)+data)
        assert exact(s,size+1)==label.encode()+data,'wrong data or wrong target'
        if hold: return s
    finally:
        if not hold: s.close()

def closed(sock):
    sock.settimeout(4)
    try: return sock.recv(1)==b''
    except (ConnectionError,OSError) as e: return not isinstance(e,TimeoutError)
    finally: sock.close()

class Node:
    routes={}
    exe="Node.exe"
    def __init__(self,engine,directory,name,main,seeds,inv,hosts,src=-1):
        folder=directory/name
        folder.mkdir(exist_ok=True)
        (folder/'sandbox.flag').touch()
        self.folder=folder
        self.routes[main]=[main]+ports(2)
        addresses=[address for base in seeds for address in self.routes[base]]
        self.args=[str(ROOT/'build/lab'/self.exe),str(folder),str(engine),','.join(map(str,self.routes[main])),
                   ','.join(map(str,addresses)),str(inv),','.join(map(str,hosts)),str(src)]
        self.open()
    def open(self):
        self.p=sp.Popen(self.args,cwd=self.folder,stdin=sp.PIPE,stdout=sp.PIPE,stderr=sp.PIPE,
                        encoding='utf-8',creationflags=getattr(sp,'CREATE_NO_WINDOW',0))
        self.id=self.snap()['Self']
    def close(self):
        if self.p.poll() is None:
            self.p.stdin.write('exit\n')
            self.p.stdin.flush()
            try: self.p.wait(timeout=12)
            except sp.TimeoutExpired:
                self.p.kill()
                self.p.wait()
                raise
    def call(self,s):
        self.p.stdin.write(s+'\n')
        self.p.stdin.flush()
        line=self.p.stdout.readline()
        if not line: raise RuntimeError('test node exited: '+self.p.stderr.read(180))
        return json.loads(line)
    def do(self,s):
        result=self.call(s)
        assert result is None, (s.split(' ')[0],result)
    def snap(self):
        result=self.call('snapshot')
        assert 'PRIVATE-SAVE-CANARY' not in str(result)
        if result['Failed']: raise RuntimeError(result['Message'])
        return result
    def world(self,who):
        return next((f['Connect'] for f in self.snap()['Friends'] if f['Id']==who.id and f['World']),None)
    def peers(self):
        return {f['Id'] for f in self.snap()['Friends']}

def enroll(owner,peer,approve=True):
    owner.do('invite')
    code=owner.call('ticket')
    assert code.startswith('RS4-')
    peer.do('join '+code)
    until(lambda:owner.snap()['Pending']==peer.id,'waiting for approval')
    assert not owner.call('ticket') and owner.snap()['Check']==peer.snap()['Check']
    assert owner.call('accept '+owner.id)
    owner.do(('accept ' if approve else 'deny ')+peer.id)
    assert owner.snap()['Seconds']==0 and not owner.call('ticket')
    assert owner.call('accept '+peer.id)
    until(lambda:not peer.snap()['Enrolling'] and not owner.snap()['Enrolling'],'ticket close')
    if approve:
        assert peer.snap()['Group']==owner.snap()['Group']
    else: assert peer.snap()['Group']!=owner.snap()['Group']
    return code

def vanilla(instance,save_to,addresses):
    """Read local Java libraries. No login, private game config or world load."""
    vm=instance/'runtime/java-runtime-epsilon/bin'
    flags=dict(cwd=save_to,creationflags=getattr(sp,'CREATE_NO_WINDOW',0),timeout=30,capture_output=True)
    build=sp.run([str(vm/'javac.exe'),'-encoding','UTF-8','-proc:none','-d',str(save_to),
                  str(ROOT/'tests/NativeList.java')],**flags)
    assert build.returncode==0,'compile LAN list harness'
    for name,entry in [('26.4.1',None),('26.2',None),('26.1',None),('1.21.11','iqc$a'),('1.21.4','hjg$a')]:
        game=instance if name=='26.4.1' else next(instance.parent.glob(name+'-*'),None)
        if not game: continue
        libraries=game.parents[1]/'libraries'
        spec=json.loads((game/(game.name+'.json')).read_text('utf-8-sig'))
        path=[]
        for lib in spec['libraries']:
            coords=lib['name'].split(':')
            if any(r.get('os',{}).get('name','windows')!='windows' for r in lib.get('rules',[])): continue
            if len(coords)>3 and coords[-1].startswith('natives-') and coords[-1]!='natives-windows':continue
            meta=lib.get('downloads',{}).get('artifact',{})
            rel=meta.get('path') or '/'.join([coords[0].replace('.','/'),coords[1],coords[2],'-'.join(coords[1:])+'.jar'])
            path.append(str(libraries/rel))
        cp=os.pathsep.join([str(save_to),str(game/(game.name+'.jar'))]+path)
        args=[str(vm/'java.exe'),'-Xmx240M','-XX:ActiveProcessorCount=2','-Dfile.encoding=UTF-8','-cp',cp,
              'helper.NativeList',entry or 'net.minecraft.client.server.LanServerDetection$LanServerDetector',*addresses]
        result=sp.run(args,**flags)
        assert result.returncode==0 and b'PASS vanilla discovery' in result.stdout,'LAN detection '+name
        print('PASS Minecraft Java '+name+' vanilla LAN list found '+str(len(addresses))+' rooms')

def run(engine,quick=False,minecraft=None):
    nodes=[]
    directory=Path(tempfile.mkdtemp(prefix='rs4-',dir=ROOT/'build/lab'))
    main=ports(8)
    games=[Game('A','26.4.1'),Game('B','Java Custom')]
    try:
        for i,name in enumerate('ABCD'[:2 if quick else 4]):
            n=Node(engine,directory,name,main[i],main[:i],main[4+i],[] if i==0 else [main[4]],
                   games[i].port if i<2 else -1)
            nodes.append(n)
            assert not n.snap()['Network'] and not n.snap()['Sharing']
            n.do('rename '+('队长' if not i else '同名成员'))
            n.do('connect')
        a,b=nodes[:2]
        print('PASS offline start, opt-in, sharing disabled')
        original=enroll(a,b)
        assert b.call('invite') and b.call('kick '+a.id)
        assert b.call('join '+original) and not b.snap()['Enrolling']
        print('PASS approval binds to device, instant invalidation, non-owner denied')
        until(lambda:a.peers()=={b.id} and b.peers()=={a.id},'mutual authentication')
        assert not b.world(a)
        a.do('share on')
        link=until(lambda:b.world(a),'world missing')
        exchange(link,'A')
        print('PASS mTLS, scoped game discovery, status metadata and 128 KiB transfer')
        if quick: return
        c,d=nodes[2:]
        enroll(a,d,False)
        assert not d.peers()
        a.do('invite')
        replacement=a.call('ticket')
        assert replacement!=original
        d.do('join '+original)
        time.sleep(3)
        assert not a.snap()['Pending'] and not d.peers()
        d.do('cancel')
        a.do('cancel')
        print('PASS denial, previous invitation isolation, cancel')
        enroll(a,c)
        until(lambda:all(len(x.peers())==2 for x in [a,b,c]),'three peers')
        assert not d.peers()
        b.do('share on')
        until(lambda:c.world(a) and c.world(b) and a.world(b) and b.world(a),'two rooms')
        pairs=[(a.world(b),'B'),(b.world(a),'A'),(c.world(a),'A'),(c.world(b),'B')]
        with concurrent.futures.ThreadPoolExecutor(4) as pool:
            for item in [pool.submit(exchange,*pair) for pair in pairs]: item.result()
        print('PASS 3 devices, 2 worlds, 4 transfers, mixed game versions')
        if minecraft: vanilla(minecraft,directory,[c.world(a),c.world(b)])
        a.close()
        b.close()
        c.close()
        b.open()
        c.open()
        until(lambda:c.peers()=={b.id} and b.peers()=={c.id},'restart without owner')
        assert not b.snap()['Sharing'] and b.call('join '+original)
        b.do('share on')
        exchange(until(lambda:c.world(b),'cold restart world'),'B')
        print('PASS owner offline, both peers cold restart, sharing resets')
        a.open()
        until(lambda:len(a.peers())==2,'owner return')
        a.do('share on')
        held=exchange(until(lambda:b.world(a),'world after restart'),'A',hold=True)
        second=exchange(until(lambda:c.world(b),'second world'),'B',hold=True)
        survivor=exchange(until(lambda:c.world(a),'retained room'),'A',hold=True)
        a.do('kick '+b.id)
        assert closed(held)
        assert closed(second)
        assert b.id not in a.peers()
        print('PASS active host and remote streams terminated after removal')
        until(lambda:not a.snap()['Rotating'] and not c.snap()['Rotating'] and a.peers()=={c.id} and c.peers()=={a.id},'key rotation',55)
        assert not b.peers()
        survivor.sendall(b'live')
        assert exact(survivor,4)==b'live'
        print('PASS authorised gameplay stays on the original TCP session across rekey')
        exchange(until(lambda:c.world(a),'survivor world'),'A')
        persistent=exchange(c.world(a),'A',hold=True)
        a.do('share off')
        assert closed(persistent) and closed(survivor)
        until(lambda:not c.world(a),'share stayed on')
        print('PASS rekey and remaining peers reconnect, sharing stop')
        a.do('share on')
        until(lambda:c.world(a),'world reopen')
        games[0].close()
        until(lambda:not a.snap()['Sharing'] and not c.world(a),'auto stop after LAN close')
        print('PASS world stopped, no implicit sharing of next world')
        a.do('pause')
        assert not a.snap()['Network'] and not a.peers()
        print('PASS network pause and clean shutdown')
    except Exception:
        for idx,n in enumerate(nodes):
            if n.p.poll() is None:
                state=n.call('snapshot')
                print(idx,{k:state[k] for k in ['Status','Notice','Request','Discovered','Seconds','Nodes','Message']},'peers',len(state['Friends']))
        raise
    finally:
        for n in nodes: n.close()
        for g in games:g.close()

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('engine',type=Path)
    p.add_argument('--quick',action='store_true')
    p.add_argument('--minecraft',type=Path)
    args=p.parse_args()
    run(args.engine.resolve(),args.quick,args.minecraft)
