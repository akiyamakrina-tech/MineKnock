"""Optional ten-minute wall-clock run. No time mocks and no system clock changes."""
import sys
from integration import Node, ROOT, ports, Path, time, tempfile, until

d=Path(tempfile.mkdtemp(prefix='expiry-',dir=ROOT/'build/lab'))
p=ports(4)
a=Node(Path(sys.argv[1]).resolve(),d,'A',p[0],[],p[2],[])
b=Node(Path(sys.argv[1]).resolve(),d,'B',p[1],[p[0]],p[3],[p[2]])
try:
    a.do('connect')
    b.do('connect')
    start=time.monotonic()
    a.do('invite')
    code=a.call('ticket')
    assert 598<=a.snap()['Seconds']<=600
    b.do('join '+code)
    until(lambda:a.snap()['Pending']==b.id,'request did not arrive')
    assert not a.call('ticket')
    print('PASS ticket claimed and unavailable during approval')
    while time.monotonic()-start<598:
        snap=a.snap()
        assert snap['Pending']==b.id and not b.peers()
        time.sleep(1)
    until(lambda:not a.snap()['Enrolling'],'expiry did not end request',8)
    elapsed=time.monotonic()-start
    assert 598<=elapsed<605
    until(lambda:not b.snap()['Enrolling'],'guest did not disconnect',15)
    assert a.call('accept '+b.id) and b.call('join '+code)
    assert a.snap()['Group']!=b.snap()['Group'] and not b.peers()
    print('PASS expired approval rejected after %.2f s, no real clock adjustment'%elapsed)
finally:
    a.close()
    b.close()
