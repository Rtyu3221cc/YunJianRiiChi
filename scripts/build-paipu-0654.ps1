param([string]$PythonPath='C:\Users\Rtyu3221\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe')
# 0.6.54 phone test build: the 0.6.53 flow plus the lobby paipu list and match replay (UI_Paipu / UI_Replay original art, per-round wall salt in engine.js).
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $repo 'build/phone-test-r24/stage/unity'
$out=Join-Path $repo 'build/release-0.6.54'
[IO.Directory]::CreateDirectory($out)|Out-Null
$setup=[IO.File]::ReadAllText((Join-Path $repo 'unity/Assets/Editor/ProjectSetup.cs'))
if($setup -notmatch 'ReleaseVersion="0\.6\.54"' -or $setup -notmatch 'ReleaseCode=102;'){throw 'This build entry is for 0.6.54/102 only'}
foreach($platform in @('android','windows')){
 $catalog=[IO.File]::ReadAllText((Join-Path $repo "unity/Assets/Resources/Majsoul/CharacterDirectory/packs-$platform.json"))
 if($catalog -notmatch "releases/download/character-resources-2026-12-saber-v2/saber-v2-$platform\.bundle"){throw "packs-$platform.json does not point Saber at the published v2 pack"}
}
function Copy-Current([string]$source,[string]$destination){
 if(Test-Path -LiteralPath $destination){if((Get-FileHash -LiteralPath $source).Hash -eq (Get-FileHash -LiteralPath $destination).Hash){return};Remove-Item -LiteralPath $destination}
 [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))|Out-Null
 Copy-Item -LiteralPath $source -Destination $destination
}
$overlay=@('LocalSaberPart','Local phone-test overlay','relative.StartsWith("Spine/40011003/2/"','?Resources.Load<T>("Majsoul/Characters/"+relative):null;')
foreach($name in @('CharacterPackService.cs','CharacterPackService.Display.cs')){
 $stageFile=Join-Path $stage ('Assets/Scripts/'+$name)
 if(-not (Test-Path -LiteralPath $stageFile)){continue}
 $stageLines=[IO.File]::ReadAllText($stageFile).Replace("`r`n","`n").Split("`n")
 $stripped=($stageLines|Where-Object{$l=$_;@($overlay|Where-Object{$l.Contains($_)}).Count -eq 0}) -join "`n"
 if($stripped -ne [IO.File]::ReadAllText((Join-Path $repo ('unity/Assets/Scripts/'+$name))).Replace("`r`n","`n")){throw "Stage $name is neither main nor main plus the Saber overlay; preserve and inspect it"}
}
if(Test-Path -LiteralPath (Join-Path $stage 'Assets/Resources/Majsoul/Characters/Spine/40011003')){throw 'Stage still carries the built-in Saber part 2'}
foreach($file in Get-ChildItem -LiteralPath (Join-Path $repo 'unity/Assets/Scripts') -File){Copy-Current $file.FullName (Join-Path $stage ('Assets/Scripts/'+$file.Name))}
$assets=Join-Path $repo 'unity/Assets/Resources/Majsoul'
foreach($folder in @('Profile','CharacterDirectory','WardrobeDirectory','Settlement/RankCalc','NativeReview/NovR10','RoomCustomization','CharacterHands','RecentOpponents','Spectate','Font','SkinEntrance','Paipu','Replay','Lobby/Fonts')){
 $source=Join-Path $assets $folder
 foreach($file in Get-ChildItem -LiteralPath $source -File -Recurse){Copy-Current $file.FullName (Join-Path $stage ('Assets/Resources/Majsoul/'+$folder+'/'+$file.FullName.Substring($source.Length+1)))}
 if(Test-Path -LiteralPath ($source+'.meta')){Copy-Current ($source+'.meta') (Join-Path $stage ('Assets/Resources/Majsoul/'+$folder+'.meta'))}
}
foreach($relative in @('Lobby/Sprites/Create/room_create_computer_text.png','Lobby/Sprites/Create/room_create_computer_text.png.meta','Characters/framing.json','Characters/voice-directory.json','Characters/voice-lines.json','Characters/native-fonts.json','Characters/native-fonts.json.meta','Characters/Fonts/character-name-brush.ttf','Characters/Fonts/character-name-brush.ttf.meta','Characters/Fonts/fengyucumaokai.ttf','Characters/Fonts/fengyucumaokai.ttf.meta','CharacterHand.shader','CharacterHand.shader.meta','TableLook/Sprites/notitle.png','TableLook/Sprites/notitle.png.meta','Wardrobe/catalog.json','Wardrobe/StaticDecoration.shader','Wardrobe/StaticDecoration.shader.meta','Actions/playback-contracts.json','Settings/music.json','SkinEntranceComposite.shader','SkinEntranceComposite.shader.meta','Characters/CharacterSpine.shader','Characters/UI/sushe_enlarge_button.png','Characters/UI/sushe_enlarge_button.png.meta')){Copy-Current (Join-Path $assets $relative) (Join-Path $stage ('Assets/Resources/Majsoul/'+$relative))}
foreach($relative in @('Assets/Editor/ProjectSetup.cs','Assets/Editor/LobbyAssetImport.cs','Assets/Editor/CharacterHandImport.cs','Assets/Editor/SkinEntranceBuild.cs','Assets/Editor/SkinEntranceBuild.cs.meta','Assets/Editor/CharacterAssetImport.cs','Assets/Editor/NativeEffectR11Import.cs','Assets/Editor/BuildCharacterPacks.cs','ProjectSettings/ProjectSettings.asset','Assets/Plugins/Android/riichi-host.androidlib/assets/engine.js','Assets/Plugins/Android/riichi-host.androidlib/assets/ai.js','Assets/Plugins/Android/riichi-host.androidlib/assets/client.js','Assets/Plugins/Android/riichi-host.androidlib/libs/riichi-host.jar')){Copy-Current (Join-Path $repo ('unity/'+$relative)) (Join-Path $stage $relative)}
Copy-Current (Join-Path $repo 'tests/Release0654Build.cs') (Join-Path $stage 'Assets/Editor/Release0654Build.cs')
$previousJava=$env:RIICHI_JAVA
$env:RIICHI_JAVA='D:\Unity\Lib\6000.6.4f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\java.exe'
$env:YUNJIAN_RELEASE_REVIEW=$out
try {
 $arguments='-batchmode -buildTarget Android -projectPath "{0}" -executeMethod YunJian.Riichi.Editor.Release0654Build.Run -logFile "{1}"' -f $stage,(Join-Path $out 'android-0.6.54.log')
 $process=Start-Process -FilePath 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe' -ArgumentList $arguments -WindowStyle Hidden -PassThru
 $process.Id | Set-Content -LiteralPath (Join-Path $out 'unity.pid')
 $process.WaitForExit()
 if($process.ExitCode -ne 0){throw '0.6.54 Android build failed; inspect android-0.6.54.log'}
 $apk=Join-Path $stage 'Builds/yunjian-riichi-unity-0.6.54.apk'
 & (Join-Path $repo 'scripts/sign-unity-apk.ps1') -ApkPath $apk -EditorPath 'D:\Unity\Lib\6000.6.4f1\Editor\Unity.exe'
 if($LASTEXITCODE -ne 0){throw 'Signing failed'}
 $final=Join-Path $repo 'dist/yunjian-riichi-unity-0.6.54.apk';Copy-Item -LiteralPath $apk -Destination $final
 [IO.File]::WriteAllText((Join-Path $repo 'dist/SHA256-yunjian-riichi-unity-0.6.54.txt'),(Get-FileHash -LiteralPath $final).Hash.ToLowerInvariant()+'  yunjian-riichi-unity-0.6.54.apk'+"`n",[Text.UTF8Encoding]::new($false))
 foreach($check in @(@('verify-character-audio-apk.py','audio'),@('verify-feedback-apk-r41.py','feature'),@('verify-profile-apk.py','profile'),@('verify-rank-content-apk.py','rank-content'),@('verify-room-feedback-apk.py','room-feedback'),@('verify-bot-room-apk.py','bot-room'),@('verify-ui-polish-apk.py','ui-polish'),@('verify-ui-feedback-apk.py','ui-feedback'),@('verify-right-style-apk.py','right-style'),@('verify-recent-opponents-apk.py','recent-opponents'),@('verify-spectate-apk.py','spectate'),@('verify-skin-entrance-apk.py','skin-entrance'),@('verify-paipu-apk.py','paipu'))){
  & $PythonPath -X utf8 (Join-Path $repo ('scripts/'+$check[0])) $final (Join-Path $repo ('dist/unity-0.6.54-'+$check[1]+'-verification.json'))
  if($LASTEXITCODE -ne 0){throw ('APK verification failed: '+$check[1])}
 }
} finally {$env:RIICHI_JAVA=$previousJava}
