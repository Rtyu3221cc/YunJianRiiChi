"""Check the recent-opponents (友人) feature in the actual APK payload."""
from pathlib import Path
from zipfile import ZipFile
import sys,json,re,hashlib,subprocess
R=Path(__file__).resolve().parent.parent;sys.path.insert(0,str(R/'tools/asset-inspector'));import UnityPy
A=R/'unity/Assets';apk=Path(sys.argv[1]);out=Path(sys.argv[2]);checks=[]
badging=subprocess.check_output([str(R/'tools/sdk/android-15/aapt2.exe'),'dump','badging',str(apk)],text=True,encoding='utf8',errors='replace')
actual=re.search(r"package: name='([^']+)' versionCode='(\d+)' versionName='([^']+)'",badging);assert actual and actual[1]=='com.yunjian.riichi.unity'
setup=(A/'Editor/ProjectSetup.cs').read_text('utf8');version=re.search(r'ReleaseVersion="([^"]+)"',setup)[1];code=int(re.search(r'ReleaseCode=(\d+)',setup)[1]);assert (actual[3],int(actual[2]))==(version,code)
def guid(p):return re.search(r'(?m)^guid: ([a-f0-9]{32})$',Path(str(p)+'.meta').read_text('utf8'))[1]
with ZipFile(apk)as z:
 names=set(z.namelist());meta=z.read('assets/bin/Data/Managed/Metadata/global-metadata.dat')
 for marker in ['RecentOpponents','PublicOpponentCard','RecentOpponent','DrawRecentOpponents','DrawFriendRow','DrawRemark','DrawRecentDelete','ToWireJson','recentOpponentsAck','FriendBrush','FriendBody']:
  assert marker.encode()in meta,'Missing runtime '+marker;checks.append(marker)
 for marker in ['RecentOpponentsReview','RecentOpponentsCapture','Release0648Build']:
  assert marker.encode()not in meta,'Editor fixture leaked '+marker
 checks.append('editor review fixtures excluded')
 # The host engine in the APK must be the repository engine with the card protocol.
 engine=z.read('assets/engine.js');assert engine==(R/'app/src/main/assets/engine.js').read_bytes()==(A/'Plugins/Android/riichi-host.androidlib/assets/engine.js').read_bytes()
 assert b'recentOpponents' in engine and b'updatePublicCard' in engine;checks.append('assets/engine.js matches both sources and carries the card protocol')
 def payload(p):return z.read('assets/bin/Data/'+guid(p))
 fonts=[]
 for relative in ['RecentOpponents/fzzzhongk.ttf','Characters/Fonts/fengyucumaokai.ttf','Font/game.ttf']:
  p=A/'Resources/Majsoul'/relative;rows=[o.read()for o in UnityPy.load(payload(p)).objects if o.type.name=='Font']
  assert len(rows)==1 and bytes(rows[0].m_FontData)==p.read_bytes(),'Font changed or missing: '+relative
  fonts.append(relative);checks.append('original font packed '+relative)
 ui=[]
 for p in sorted((A/'Resources/Majsoul/RecentOpponents').glob('*.png')):
  rows=[o.read_typetree()for o in UnityPy.load(payload(p)).objects if o.type.name=='Texture2D'];assert len(rows)==1,p.name
  png=p.read_bytes();dims=(int.from_bytes(png[16:20],'big'),int.from_bytes(png[20:24],'big'));assert (rows[0]['m_Width'],rows[0]['m_Height'])==dims and rows[0]['m_MipCount']==1,p.name
  ui.append({'file':p.name,'width':dims[0],'height':dims[1]})
 checks.append('%d original friend UI textures at source size'%len(ui))
source={}
for name in ['RecentOpponents.cs','LobbyController.RecentOpponents.cs','LobbyController.PlayerInfo.cs','LobbyController.cs','NativePanel.cs','RiichiClient.cs','RiichiClient.Session.cs','RoomProtocol.cs']:
 data=(A/'Scripts'/name).read_bytes();assert data==(R/'build/phone-test-r24/stage/unity/Assets/Scripts'/name).read_bytes(),'Stale stage '+name;source[name]=hashlib.sha256(data).hexdigest()
report=dict(version=version,versionCode=code,checks=len(checks),passed=checks,fonts=fonts,uiTextures=ui,sourceSHA256=source,bytes=apk.stat().st_size,sha256=hashlib.sha256(apk.read_bytes()).hexdigest(),androidDeviceTested=False)
out.parent.mkdir(parents=True,exist_ok=True);out.write_bytes((json.dumps(report,ensure_ascii=False,indent=2)+'\n').encode('utf8'));print('RECENT OPPONENTS APK PASS',len(checks),'checks')
