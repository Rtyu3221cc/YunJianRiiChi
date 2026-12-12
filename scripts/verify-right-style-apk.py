"""Check the R17 wardrobe frame and request classification in the actual APK."""
from pathlib import Path
from zipfile import ZipFile
import sys,json,re,hashlib,subprocess
R=Path(__file__).resolve().parent.parent;apk=Path(sys.argv[1]);out=Path(sys.argv[2]);checks=[]
setup=(R/'unity/Assets/Editor/ProjectSetup.cs').read_text('utf8');version=re.search(r'ReleaseVersion="([^"]+)"',setup)[1];code=int(re.search(r'ReleaseCode=(\d+)',setup)[1])
badging=subprocess.check_output([str(R/'tools/sdk/android-15/aapt2.exe'),'dump','badging',str(apk)],text=True,encoding='utf8',errors='replace')
assert f"versionName='{version}'" in badging and f"versionCode='{code}'" in badging
with ZipFile(apk) as archive:
 meta=archive.read('assets/bin/Data/Managed/Metadata/global-metadata.dat')
 for name in ['get_RoomCustomizationBlocked','requestOperation','WardrobeFrame','DrawWardrobeCategories','DrawWardrobePresetList','DrawWardrobePresetUse','FlushCharacterSelection']:
  assert name.encode() in meta,'Missing R17 runtime '+name;checks.append(name)
 for name in ['UiFeedbackR16Review','UiFeedbackR16Capture','RightStyleR17Review','RightStyleR17Capture','RightStyleR17LoopbackServer','LoopbackServer','ReviewWardrobeUi','Release0647Build']:
  assert name.encode() not in meta,'Editor fixture included '+name
 checks.append('HTTP fixture and editor probes excluded')
source={}
for name in ['RiichiClient.cs','LobbyController.cs','LobbyController.RoomCustomization.cs','LobbyController.WardrobeShared.cs','LobbyController.Wardrobe.cs','RoomCustomizationLayout.cs']:
 data=(R/'unity/Assets/Scripts'/name).read_bytes();assert data==(R/'build/phone-test-r24/stage/unity/Assets/Scripts'/name).read_bytes(),'Stale stage '+name;source[name]=hashlib.sha256(data).hexdigest()
report=dict(version=version,versionCode=code,checks=len(checks),passed=checks,sourceSHA256=source,bytes=apk.stat().st_size,sha256=hashlib.sha256(apk.read_bytes()).hexdigest(),androidDeviceTested=False)
out.parent.mkdir(parents=True,exist_ok=True);out.write_bytes((json.dumps(report,ensure_ascii=False,indent=2)+'\n').encode('utf8'));print('R17 APK PASS',len(checks),'frame and request runtime checks')
