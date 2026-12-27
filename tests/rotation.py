"""Verify an old protected gameplay stream still obeys later membership changes."""
from integration import Node, Game, ROOT, Path, tempfile, until, ports, exchange, closed, enroll, exact
import sys

def run(engine):
    folder=Path(tempfile.mkdtemp(prefix='rotation-',dir=ROOT/'build/lab'))
    p=ports(8)
    game=Game('A','any')
    nodes=[]
    live=[]
    try:
        for i in range(4):
            n=Node(engine,folder,str(i),p[i],p[:i],p[4+i],[p[4]] if i else [],game.port if not i else -1)
            nodes.append(n)
            n.do('connect')
            if i:enroll(nodes[0],n)
        a,b,c,d=nodes
        a.do('share on')
        until(lambda:all(len(n.peers())==3 for n in nodes),'four peer mesh')
        for n in [b,c,d]:
            live.append(exchange(until(lambda:n.world(a),'entry'),'A',4096,True))
        a.do('kick '+d.id)
        assert closed(live[2])
        until(lambda:not a.snap()['Rotating'] and a.peers()=={b.id,c.id} and all(not n.snap()['Rotating'] and len(n.peers())==2 and n.world(a) for n in [b,c]),'first rotation',55)
        for s in live[:2]:
            s.sendall(b'ok')
            assert exact(s,2)==b'ok'
        live.append(exchange(c.world(a),'A',4096,True))
        print('PASS four approved peers, two retained games and one new stream after rotation')
        a.do('kick '+c.id)
        assert closed(live[1]) and closed(live[3])
        until(lambda:not a.snap()['Rotating'] and not b.snap()['Rotating'] and b.world(a) and b.peers()=={a.id},'second rotation',55)
        live[0].sendall(b'still here')
        assert exact(live[0],10)==b'still here'
        a.do('share off')
        assert closed(live[0])
        print('PASS second removal closes previous and current streams, remaining player stays connected')
    finally:
        for s in live:s.close()
        for n in nodes:n.close()
        game.close()

if __name__=='__main__':
    run(Path(sys.argv[1]).resolve())
