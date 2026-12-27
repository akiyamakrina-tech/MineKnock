"""Real off-screen WPF windows. Invoke UIA controls, never touch the user's clipboard."""
import sys
from integration import Node, Path, ROOT, Game, ports, tempfile, time, until, exchange, closed

class Desk(Node):
    exe='Desk.exe'
    def click(self,label):
        self.do('click '+label)
        time.sleep(.26)
    def want(self,label,seconds=10):
        until(lambda:self.call('has '+label),label,seconds)
    def permit(self,action):
        self.click(action)
        self.want('仅在你同意后联网')
        self.click('同意并联网')

def run(engine):
    d=Path(tempfile.mkdtemp(prefix='window-',dir=ROOT/'build/lab'))
    p=ports(4)
    game=Game('A','Java')
    nodes=[]
    try:
        a=Desk(engine,d,'A',p[0],[],p[2],[],game.port)
        nodes.append(a)
        b=Desk(engine,d,'B',p[1],[p[0]],p[3],[p[2]])
        nodes.append(b)
        a.want('尚未联网')
        b.want('尚未联网')
        a.click('使用帮助')
        a.want('每台设备单独邀请')
        a.click('许可与源码')
        a.want('第三方许可与源码')
        a.click('许可原文')
        a.want('离线许可原文')
        a.click('GPL v3')
        a.click('返回说明')
        a.want('第三方许可与源码')
        a.click('返回帮助')
        a.want('每台设备单独邀请')
        assert not a.snap()['Network']
        a.click('关闭')
        a.click('小队管理')
        a.want('获批设备')
        a.click('关闭')
        print('PASS two actual WPF windows, offline, management and guide')
        a.permit('邀请好友')
        a.want('复制邀请')
        code=a.call('ticket')
        b.permit('加入小队')
        b.do('paste '+code)
        b.click('加入小队')
        a.want('审核入队申请',30)
        b.want('等待队长核对校验码',20)
        assert a.snap()['Check']==b.snap()['Check']
        a.click('核对并同意')
        assert a.call('ticket')=='' and not a.snap()['Seconds']
        print('PASS opt-in, invite, paste, compare, accept and instant invalidation via UI')
        until(lambda:a.peers()=={b.id} and b.peers()=={a.id},'window connectivity')
        a.click('分享我的局域网世界，已关闭')
        addr=until(lambda:b.world(a),'world')
        a.do('minimize')
        connection=exchange(addr,'A',hold=True)
        a.do('restore')
        a.click('小队管理')
        a.click('移除')
        a.want('移除这台设备？')
        a.click('移除并撤权')
        assert closed(connection) and not a.peers()
        print('PASS sharing, minimize with live transport, restore, confirmation and kick via UI')
        a.click('小队管理')
        a.click('连接与隐私')
        a.click('暂停联网')
        a.click('暂停联网')
        a.want('尚未联网')
        assert not a.snap()['Network']
        print('PASS pause control, no clipboard or foreground input')
    finally:
        for n in nodes: n.close()
        game.close()

if __name__=='__main__':
    run(Path(sys.argv[1]).resolve())
