"""Check the spectate (观战) feature in the actual APK payload."""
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
 meta=z.read('assets/bin/Data/Managed/Metadata/global-metadata.dat')
 for marker in ['IsSpectating','LobbySpectate','EnterSpectatorTable','ReleaseSpectator','OpenSpectatePage','SelectSpectateRoom','CancelSpectateEntry','preparingOnly','CanViewCard','CanSwitchSeat','PortraitAction','DrawSpectatorChrome','RefreshList']:
  assert marker.encode()in meta,'Missing runtime '+marker;checks.append(marker)
 for marker in ['SpectateReview','SpectateTableReview','Release0649Build']:
  assert marker.encode()not in meta,'Editor fixture leaked '+marker
 checks.append('editor review fixtures excluded')
 # The phone host engine must be the repository engine with the spectate protocol.
 engine=z.read('assets/engine.js');assert engine==(R/'app/src/main/assets/engine.js').read_bytes()==(A/'Plugins/Android/riichi-host.androidlib/assets/engine.js').read_bytes()
 for op in [b'spectatorState',b'spectatorLeave',b'playerCard',b'SPECTATE_WAIT',b'requireLobby']:assert op in engine,op
 checks.append('assets/engine.js matches both sources and carries the spectate protocol')
 # The host service classes come from the rebuilt JAR, which must carry the LAN list query.
 jar=(A/'Plugins/Android/riichi-host.androidlib/libs/riichi-host.jar').read_bytes()
 dex=b''.join(z.read(n)for n in z.namelist()if re.fullmatch(r'classes\d*\.dex',n))
 assert b'YUNJIAN-LIST/1' in dex,'Host LAN list query missing from dex';checks.append('host dex answers YUNJIAN-LIST/1')
 def payload(p):return z.read('assets/bin/Data/'+guid(p))
 ui=[]
 for p in sorted((A/'Resources/Majsoul/Spectate').glob('*.png')):
  rows=[o.read_typetree()for o in UnityPy.load(payload(p)).objects if o.type.name=='Texture2D'];assert len(rows)==1,p.name
  png=p.read_bytes();dims=(int.from_bytes(png[16:20],'big'),int.from_bytes(png[20:24],'big'));assert (rows[0]['m_Width'],rows[0]['m_Height'])==dims and rows[0]['m_MipCount']==1,p.name
  ui.append({'file':p.name,'width':dims[0],'height':dims[1]})
 assert len(ui)==3;checks.append('%d original spectate UI textures at source size'%len(ui))
source={}
for name in ['RiichiClient.Spectate.cs','RiichiClient.TableProfiles.cs','LobbyController.Spectate.cs','LobbyController.PlayerInfo.cs','LobbyController.cs','LanRoomDiscovery.cs','RoomProtocol.cs','RiichiClient.cs','TableRenderer.cs']:
 data=(A/'Scripts'/name).read_bytes();assert data==(R/'build/phone-test-r24/stage/unity/Assets/Scripts'/name).read_bytes(),'Stale stage '+name;source[name]=hashlib.sha256(data).hexdigest()
report=dict(version=version,versionCode=code,checks=len(checks),passed=checks,uiTextures=ui,hostJarSHA256=hashlib.sha256(jar).hexdigest(),sourceSHA256=source,bytes=apk.stat().st_size,sha256=hashlib.sha256(apk.read_bytes()).hexdigest(),androidDeviceTested=False)
out.parent.mkdir(parents=True,exist_ok=True);out.write_bytes((json.dumps(report,ensure_ascii=False,indent=2)+'\n').encode('utf8'));print('SPECTATE APK PASS',len(checks),'checks')
