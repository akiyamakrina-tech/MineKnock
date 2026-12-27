"""Concurrent invitation, rejected reuse, rekey and stream budget in a local team."""
from integration import Node, Game, ROOT, Path, tempfile, until, ports, exchange, closed, enroll
import sys, time, concurrent.futures, socket

def run(engine):
    directory=Path(tempfile.mkdtemp(prefix='limits-',dir=ROOT/'build/lab'))
    p=ports(8)
    nodes=[]
    game=Game('A','any')
    connections=[]
    try:
        for i in range(4):
            peer=Node(engine,directory,'test'+str(i),p[i],p[:i],p[i+4],
                      [p[4]] if i!=0 else [],game.port if i==0 else -1)
            nodes.append(peer)
            peer.do('connect')
            peer.do('rename SameName')
        a,b,c,d=nodes
        a.do('invite')
        invitation=a.call('ticket')
        with concurrent.futures.ThreadPoolExecutor(2) as workers:
            for job in [workers.submit(n.do,'join '+invitation) for n in [b,c]]:job.result()
        claimed=until(lambda:a.snap()['Pending'],'claim')
        assert claimed in (b.id,c.id)
        winner,loser=(b,c) if claimed==b.id else (c,b)
        assert winner.snap()['Check']==a.snap()['Check']
        assert a.call('accept '+loser.id)
        time.sleep(1)
        assert not winner.peers() and not loser.peers()
        a.do('accept '+claimed)
        until(lambda:winner.peers()=={a.id} and not a.snap()['Enrolling'],'admitted')
        assert not a.call('ticket')
        assert not loser.peers()
        assert len(a.snap()['Members'])==2
        loser.do('cancel')
        print('PASS two simultaneous claims, same name, only the approved device joined')
        a.do('share on')
        link=until(lambda:winner.world(a),'live world')
        until(lambda:not a.snap()['Streams'],'initial probe close')
        for i in range(3):
            connections.append(exchange(link,'A',32768,True))
        assert a.snap()['Streams']==3
        try: exchange(link,'A',4096)
        except (OSError,EOFError):pass
        else: raise AssertionError('fourth connection passed')
        assert a.snap()['Streams']==3
        for line in connections:
            line.sendall(b't')
            assert line.recv(1)==b't'
        print('PASS per-device stream budget 3, overflow refused without dropping live clients')
        a.do('share off')
        for line in connections: assert closed(line)
        connections.clear()
        enroll(a,loser)
        until(lambda:len(a.peers())==2 and len(loser.peers())==2,'two approved')
        loser.close()
        a.do('invite')
        live=a.call('ticket')
        assert live!=invitation
        a.do('kick '+winner.id)
        assert not a.call('ticket') and not a.snap()['Enrolling']
        until(lambda:not a.snap()['Rotating'],'rotation')
        assert not a.peers()
        winner.close()
        loser.open()
        d.do('join '+live)
        time.sleep(4)
        assert not d.peers() and not a.peers() and not loser.peers()
        d.do('cancel')
        enroll(a,loser)
        until(lambda:a.peers()=={loser.id} and loser.peers()=={a.id},'offline catch-up')
        assert len(a.snap()['Members'])==2
        winner.open()
        time.sleep(5)
        assert not winner.peers() and a.peers()=={loser.id}
        print('PASS kick cancels unclaimed ticket, fresh grant recovers missed rotation, no duplicate seat')
        a.do('invite')
        lost=a.call('ticket')
        a.close()
        a.open()
        assert not a.snap()['Enrolling'] and not a.call('ticket')
        d.do('join '+lost)
        time.sleep(5)
        assert not a.snap()['Pending'] and not d.peers()
        d.do('cancel')
        print('PASS restart never revives a pending invitation')
    finally:
        for line in connections:line.close()
        for n in nodes:n.close()
        game.close()

if __name__=='__main__':
    run(Path(sys.argv[1]).resolve())
