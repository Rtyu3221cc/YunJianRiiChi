"""Check the dynamic-skin lobby entrance (进场效果) in the actual APK payload."""
from pathlib import Path
from zipfile import ZipFile
import sys,json,re,hashlib,subprocess
R=Path(__file__).resolve().parent.parent;sys.path.insert(0,str(R/'tools/asset-inspector'));import UnityPy
A=R/'unity/Assets';M=A/'Resources/Majsoul';S=R/'build/phone-test-r24/stage/unity/Assets'
apk=Path(sys.argv[1]);out=Path(sys.argv[2]);checks=[]
badging=subprocess.check_output([str(R/'tools/sdk/android-15/aapt2.exe'),'dump','badging',str(apk)],text=True,encoding='utf8',errors='replace')
actual=re.search(r"package: name='([^']+)' versionCode='(\d+)' versionName='([^']+)'",badging);assert actual and actual[1]=='com.yunjian.riichi.unity'
setup=(A/'Editor/ProjectSetup.cs').read_text('utf8');version=re.search(r'ReleaseVersion="([^"]+)"',setup)[1];code=int(re.search(r'ReleaseCode=(\d+)',setup)[1]);assert (actual[3],int(actual[2]))==(version,code)
def guid(p):return re.search(r'(?m)^guid: ([a-f0-9]{32})$',Path(str(p)+'.meta').read_text('utf8'))[1]
catalogs={}
with ZipFile(apk)as z:
 names=set(z.namelist())
 meta=z.read('assets/bin/Data/Managed/Metadata/global-metadata.dat')
 # Runtime entrance code: add-on download/backfill, entrance asset, offscreen visual and lobby trigger.
 for marker in ['SkinEntranceAsset','SkinEntranceVisual','SkinEntranceAudio','SkinEntranceOrder','CharacterEntranceRecord','ScanEntrances','DownloadEntrance','EntranceVerified','DrawHomeEntranceEffect','TickHomeEntrance','PlayEntranceSound','ResultCelebration','BeginCelebration','SkinPreview','DrawSkinPreviewButton','CanPreviewSkin','ResourceStorage','FreeBytes','EntranceStatus','EntranceRetry','skin-entrance-failures.jsonl','sushe_enlarge_button','DisplayCard','LoadDisplayAsset','WarmDormCards','HandleTouches','ChangeZoom','ClampPan']:
  assert marker.encode()in meta,'Missing runtime '+marker;checks.append('runtime '+marker)
 for marker in ['进场附件未就绪，仅显示人物动作','重试附件','已安装，进场附件可稍后重试','已取消，可继续']:
  assert marker.encode('utf8')in meta,'Missing UI text '+marker;checks.append('UI text '+marker)
 for marker in ['SkinEntranceReview','SkinEntranceBuild','Release0650Build','Release0651Build','Release0652Build','Release0653Build','SkinPreviewReview','SkinCelebrateReview','SkinLoadingReview','DormFixReview','SevenFixesReview']:
  assert marker.encode()not in meta,'Editor fixture leaked '+marker
 checks.append('editor build/review code excluded')
 # 0.6.53: Saber v2 is a published pack, so the phone-test overlay is gone.
 assert b'LocalSaberPart' not in meta,'Saber phone-test overlay still compiled';checks.append('Saber phone-test overlay removed')
 def payload(p):
  key='assets/bin/Data/'+guid(p);assert key in names,'Missing payload for '+str(p.relative_to(A));return z.read(key)
 # The in-APK catalogs must be the merged ones, byte for byte, with 41 published entrance add-ons each.
 for platform in ['android','windows']:
  src=M/('CharacterDirectory/packs-%s.json'%platform);rows=[o.read_typetree()for o in UnityPy.load(payload(src)).objects if o.type.name=='TextAsset'];assert len(rows)==1
  text=rows[0]['m_Script'];text=text.encode('utf8','surrogateescape')if isinstance(text,str)else bytes(text)
  assert text==src.read_bytes(),'Stale catalog '+platform
  data=json.loads(text);assert data['platform']==platform and len(data['packs'])==127;entries=[r['entrance']for r in data['packs']if r.get('entrance')]
  assert len(entries)==41,(platform,len(entries))
  # v1 add-ons stay on the first release; the 37 celebration updates (v2) use their own immutable release.
  release={1:'character-entrance-2026-12',2:'character-entrance-2026-12-v2'}
  for e in entries:assert e['version'] in release and e['url']=='https://github.com/Rtyu3221cc/YunJianRiiChi/releases/download/%s/%s'%(release[e['version']],e['file'])and e['file'].endswith('-entrance-v%d-%s.bundle'%(e['version'],platform))and len(e['sha256'])==64,e
  v2=sum(e['version']==2 for e in entries);assert v2==37,(platform,v2)
  saber=next(r for r in data['packs']if r['key']=='saber')
  assert saber['version']==2 and saber['file']=='saber-v2-%s.bundle'%platform and saber['url']=='https://github.com/Rtyu3221cc/YunJianRiiChi/releases/download/character-resources-2026-12-saber-v2/'+saber['file'] and len(saber['sha256'])==64,saber
  checks.append('%s catalog points Saber at the published v2 pack'%platform)
  catalogs[platform]=dict(entrance=len(entries),v2=v2,sha256=hashlib.sha256(text).hexdigest());checks.append('%s catalog matches source with 41 entrance add-ons (%d v2)'%(platform,v2))
 # Composite shader, built-in 一姬 greeting asset/audio and the resource-name font are packed.
 for p,kind in [(M/'SkinEntranceComposite.shader','Shader'),(M/'SkinEntrance/400107/Entrance.asset','MonoBehaviour'),(M/'Font/resource-names.otf','Font')]:
  types={o.type.name for o in UnityPy.load(payload(p)).objects};assert kind in types,(p.name,types);checks.append('%s packed as %s'%(p.name,kind))
 # CharacterSpine is an always-included shader, so it lives in globalgamemanagers.assets; it must carry the lobby canvas mask.
 shared=b''.join(z.read(n)for n in sorted(names,key=lambda n:(len(n),n))if re.fullmatch(r'assets/bin/Data/globalgamemanagers\.assets(\.split\d+)?',n))
 assert b'YunJian/CharacterSpine' in shared and b'_CharacterMaskRect' in shared and b'_CharacterMaskEnabled' in shared,'Stale CharacterSpine shader';checks.append('CharacterSpine shader carries the lobby canvas mask')
 audio=M/'SkinEntrance/400107/Audio/YJ_SE_400107/greeting.mp3';key='assets/bin/Data/'+guid(audio)
 assert key in names and key+'.resource' in names,'Missing built-in greeting audio';checks.append('400107 greeting audio clip and stream packed')
source={}
for name in ['CharacterPackService.Entrance.cs','SkinEntranceAsset.cs','SkinEntranceVisual.cs','LobbyController.SkinEntrance.cs','CharacterIllustration.cs','LobbyController.cs','LobbyController.Preload.cs','LobbyController.Dorm.cs','CharacterResourceUi.cs','ResourceDownloadUi.cs','WardrobePackService.cs','NativePanel.cs','RiichiClient.Session.cs','TableRenderer.cs','LobbyController.SkinPreview.cs','ResourceStorage.cs','ResultCelebration.cs','CharacterFraming.cs','RiichiClient.cs','CharacterPackService.cs','CharacterPackService.Display.cs','CharacterRoster.cs']:
 data=(A/'Scripts'/name).read_bytes();assert data==(S/'Scripts'/name).read_bytes(),'Stale stage '+name;source[name]=hashlib.sha256(data).hexdigest()
assert b'????' not in (A/'Scripts/CharacterPackService.cs').read_bytes(),'Garbled status text in CharacterPackService.cs';checks.append('CharacterPackService status text not garbled')
checks.append('%d entrance/seven-fix/dorm-fix sources identical in stage'%len(source))
assert not (S/'Resources/Majsoul/Characters/Spine/40011003').exists(),'Stage still carries the built-in Saber part 2';checks.append('built-in Saber part 2 removed from stage Resources')
report=dict(version=version,versionCode=code,checks=len(checks),passed=checks,catalogs=catalogs,sourceSHA256=source,bytes=apk.stat().st_size,sha256=hashlib.sha256(apk.read_bytes()).hexdigest(),androidDeviceTested=False)
out.parent.mkdir(parents=True,exist_ok=True);out.write_bytes((json.dumps(report,ensure_ascii=False,indent=2)+'\n').encode('utf8'));print('SKIN ENTRANCE APK PASS',len(checks),'checks')
