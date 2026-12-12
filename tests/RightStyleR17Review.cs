using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace YunJian.Riichi.Editor {
 [InitializeOnLoad] public static class RightStyleR17Review {
  const string Key="RightStyleR17Review";
  static RightStyleR17Review(){EditorApplication.update+=()=>{if(EditorApplication.isPlaying&&!EditorApplication.isCompiling&&SessionState.GetBool(Key,false)){SessionState.SetBool(Key,false);UnityEngine.Object.FindAnyObjectByType<RiichiClient>().gameObject.AddComponent<RightStyleR17Capture>();}};}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Bootstrap(){if(!SessionState.GetBool(Key,false))return;PlayerRecord.PreviewOnly=true;CharacterRoster.PreviewOnly=true;PlayerPrefs.DeleteKey("riichi.wardrobe.presets.v3");CharacterPackService.RespectPreviewAvailability=true;WardrobePackService.RespectPreviewAvailability=true;CharacterPackService.RootOverride=Environment.GetEnvironmentVariable("YUNJIAN_R10_OUT")+"/unused-characters";WardrobePackService.RootOverride=Environment.GetEnvironmentVariable("YUNJIAN_R10_OUT")+"/unused-wardrobes";}
  public static void Run(){PlayerSettings.companyName="YunJianReview";PlayerSettings.productName="RightStyleR17";EditorSceneManager.OpenScene("Assets/Scenes/Table.unity");SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
 }
 public sealed class RightStyleR17Capture:MonoBehaviour {
  const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
  [Serializable] class Report{public int checks;public List<string> passed=new List<string>();}
  readonly Report report=new Report();readonly List<string> chapters=new List<string>();RiichiClient client;LobbyController lobby;TableRenderer table;TableEffects effects;string output;System.Diagnostics.Process encoder;RenderTexture rt;Texture2D pixels;int frame;
  void Check(bool ok,string reason){if(!ok)throw new Exception(reason);report.checks++;report.passed.Add(reason);}
  IEnumerator Wait(int n=8){for(int i=0;i<n;i++)yield return null;}
  IEnumerator Shot(string name){yield return Wait();yield return new WaitForEndOfFrame();var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(output+"/"+name+".png",t.EncodeToPNG());Destroy(t);}
  int captureWidth,captureHeight;
  void StartFilm(){captureWidth=Screen.width;captureHeight=Screen.height;rt=new RenderTexture(captureWidth,captureHeight,0,RenderTextureFormat.ARGB32);rt.Create();pixels=new Texture2D(captureWidth,captureHeight,TextureFormat.RGB24,false);string repo=Environment.GetEnvironmentVariable("YUNJIAN_R10_REPO");encoder=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{FileName=@"C:\Users\Rtyu3221\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe",Arguments="-X utf8 \""+repo+"/scripts/encode-unity-capture-r40.py\" --output \""+output+"/right-style-raw.mp4\" --width "+captureWidth+" --height "+captureHeight+" --fps 20",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true});}
  IEnumerator Film(string label,float seconds,Action<int> action=null){chapters.Add(frame+" "+label);for(int i=0;i<Mathf.RoundToInt(seconds*20);i++){action?.Invoke(i);yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);var before=RenderTexture.active;RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,captureWidth,captureHeight),0,0);RenderTexture.active=before;var bytes=pixels.GetRawTextureData();encoder.StandardInput.BaseStream.Write(bytes,0,bytes.Length);frame++;}}
  IEnumerator Start(){output=Environment.GetEnvironmentVariable("YUNJIAN_R10_OUT");Directory.CreateDirectory(output);client=GetComponent<RiichiClient>();table=GetComponent<TableRenderer>();effects=GetComponent<TableEffects>();client.SessionPreviewOnly=true;client.BeginLobbyValidation("november-local");lobby=client.Lobby;GetComponent<ResourceRoomCoordinator>().enabled=false;GetComponent<CharacterPackService>().StopAllCoroutines();GetComponent<WardrobePackService>().StopAllCoroutines();CharacterPackService.RespectPreviewAvailability=false;WardrobePackService.RespectPreviewAvailability=true;CharacterPackService.ResetForReview();WardrobePackService.ResetForReview();AudioListener.volume=0;client.ValidationCaptureRequests=true;
   var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0){object next;try{var t=stack.Peek();if(!t.MoveNext()){stack.Pop();continue;}next=t.Current;if(next is IEnumerator nested){stack.Push(nested);continue;}}catch(Exception e){if(encoder!=null&&!encoder.HasExited)encoder.Kill();File.WriteAllText(output+"/partial-report.json",JsonUtility.ToJson(report,true));if(server!=null)File.WriteAllLines(output+"/http-requests.jsonl",server.Bodies);File.WriteAllText(output+"/failed.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);yield break;}yield return next;}
   encoder.StandardInput.Close();while(!encoder.HasExited)yield return null;Check(encoder.ExitCode==0,"video encoded");File.WriteAllText(output+"/report.json",JsonUtility.ToJson(report,true));File.WriteAllLines(output+"/chapters.txt",chapters);EditorApplication.Exit(0);
  }



  RightStyleR17LoopbackServer server;
  void OnDestroy(){server?.Dispose();}
  object Field(object obj,string key)=>obj.GetType().GetField(key,Private).GetValue(obj);
  void Set(object obj,string key,object value)=>obj.GetType().GetField(key,Private).SetValue(obj,value);
  IEnumerator Press(string id){Check(lobby.ValidationTarget(id).width>0,"visible control: "+id);lobby.ValidationPress(id);yield return Wait(5);}
  IEnumerator Dispatch(string id){Check(lobby.ValidationTarget(id).width>0,"visible transport control: "+id);lobby.ValidationPress(id);yield return new WaitForEndOfFrame();}
  RoomView Room(int count=4){var v=DressPreviewStates.Base("r16-room",new WardrobeLoadout(),"yiji",400101,"测试玩家");v.n=4;v.players=v.players.Take(count).ToArray();v.phase="lobby";v.host=true;v.pin="413373";v.resourceProtocol=1;return v;}
  void Reply(RoomView room){server.Reply=JsonUtility.ToJson(new RoomReply{ok=true,state=room});}
  void Geometry(string name){
   var q=lobby.ReviewWardrobeUi;
   Check(Mathf.Abs(q.frame.width-1581)<.1f&&Mathf.Abs(q.frame.height-889.6f)<.1f,"original native frame dimensions: "+name);
   Check(Mathf.Abs(q.presets.width-258.11f)<.1f&&Mathf.Abs(q.presets.height-782.95f)<.1f,"native scroll viewport without ten-item compression: "+name);
   Check(Mathf.Abs(q.presets.xMin-q.frame.xMin+207.68f)<.2f,"preset column follows the right-hand reference beside its frame: "+name);
   Check(Mathf.Abs(q.categories.width-680)<.1f&&Mathf.Abs(q.categories.height-570)<.1f,"native category viewport: "+name);
   Check(Mathf.Abs(q.use.width-246.45f)<.1f&&Mathf.Abs(q.use.height-82.08f)<.1f,"original use button dimensions: "+name);
   Check(Mathf.Abs(q.pane.width-764.3286f)<.2f,"native preview width: "+name);
   var cards=q.cards.Values.OrderBy(r=>r.y).ThenBy(r=>r.x).ToArray();Check(cards.Length>=4,"native grid has four visible columns: "+name);
   Check(cards.Take(4).All(r=>Mathf.Abs(r.width-140)<.1f&&Mathf.Abs(r.height-140)<.1f),"native 140 pixel cards: "+name);
   for(int i=1;i<4;i++)Check(Mathf.Abs(cards[i].x-cards[i-1].x-163)<.1f,"native compact 163 pixel pitch: "+name);
   string prefix=name.StartsWith("dorm")?"dress-preset-":"room-preset-";
   if(name.EndsWith("select")){
    Check(lobby.ValidationTarget(prefix+"9").width==0,"preset ten initially requires scrolling: "+name);
    var a=lobby.ValidationTarget(prefix+"0");var b=lobby.ValidationTarget(prefix+"1");float scale=Mathf.Min(Screen.safeArea.height/1080f,Screen.safeArea.width/1920f);
    Check(Mathf.Abs(a.height/scale-102)<.2f&&Mathf.Abs((b.y-a.y)/scale-105.42f)<.2f,"full size native tabs and spacing: "+name);
   }
   File.WriteAllText(output+"/"+name+"-geometry.json",JsonUtility.ToJson(q,true));
  }
  string buttonHash;float buttonSaturation,buttonGoldFraction,goldFraction;int buttonFrame;readonly Dictionary<string,Rect> pixelRects=new Dictionary<string,Rect>();
  IEnumerator ButtonPixels(string id){
   yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();var r=lobby.ValidationTarget(id);if(r.width>0)pixelRects[id]=r;else if(pixelRects.TryGetValue(id,out var cached))r=cached;
   if(r.width<=0&&id.EndsWith("preset-use")){var d=lobby.ReviewWardrobeUi.use;var safe=Screen.safeArea;float scale=Mathf.Min(safe.height/1080f,safe.width/1920f);r=new Rect(safe.x+d.x*scale,Screen.height-safe.yMax+(safe.height-1080*scale)/2+d.y*scale,d.width*scale,d.height*scale);}
   int x=Mathf.RoundToInt(r.x)+10,y=Screen.height-Mathf.RoundToInt(r.yMax)+10,w=Mathf.RoundToInt(r.width)-20,h=Mathf.RoundToInt(r.height)-20;
   Check(w>5&&h>5,"button crop is visible: "+id);var pixels=image.GetPixels(x,y,w,h);byte[] bytes=new byte[pixels.Length*3];float saturation=0;int gold=0;
   for(int i=0;i<pixels.Length;i++){var c=pixels[i];bytes[i*3]=(byte)Mathf.RoundToInt(c.r*255);bytes[i*3+1]=(byte)Mathf.RoundToInt(c.g*255);bytes[i*3+2]=(byte)Mathf.RoundToInt(c.b*255);Color.RGBToHSV(c,out _,out float s,out _);saturation+=s;if(c.r>c.b+.15f&&c.g>c.b+.08f)gold++;}
   using(var hash=System.Security.Cryptography.SHA256.Create())buttonHash=BitConverter.ToString(hash.ComputeHash(bytes));buttonSaturation=saturation/pixels.Length;buttonGoldFraction=(float)gold/pixels.Length;
   if(id=="room-customize"){var crop=new Texture2D(w,h,TextureFormat.RGB24,false);crop.SetPixels(pixels);crop.Apply();File.WriteAllBytes(output+"/customize-frame-"+(buttonFrame++)+".png",crop.EncodeToPNG());Destroy(crop);File.AppendAllText(output+"/button-colors.txt",buttonFrame+" "+buttonGoldFraction+" "+buttonSaturation+" "+buttonHash+"\n");}Destroy(image);
  }
  IEnumerator UntilIdle(){float end=Time.realtimeSinceStartup+12;while(client.Busy&&Time.realtimeSinceStartup<end)yield return null;Check(!client.Busy,"HTTP request finishes");yield return Wait(8);}
  IEnumerator PendingMembership(string op,string gold){
   Check(client.Busy&&client.CommandBusy,"actual HTTP command is pending: "+op);int samples=0;float began=Time.realtimeSinceStartup,end=began+12;
   while(client.Busy&&samples<6&&Time.realtimeSinceStartup<end){
    Check(!client.RoomCustomizationBlocked&&lobby.ReviewRoomCustomizationAllowed,"appearance remains available during "+op);
    yield return ButtonPixels("room-customize");Check(buttonGoldFraction>=goldFraction*.95f,"gold button pixel coverage is retained during "+op);samples++;
    File.AppendAllText(output+"/pending-frames.txt",op+" sample="+samples+" elapsed="+(Time.realtimeSinceStartup-began)+" busy="+client.Busy+" requests="+server.Bodies.Length+"\n");
   }
   Check(samples>=3,"sampled multiple rendered pending frames: "+op+" samples="+samples+" elapsed="+(Time.realtimeSinceStartup-began)+" busy="+client.Busy);yield return Film(op+" · 实际请求等待时装扮按钮保持金色",.15f);server.Release();yield return UntilIdle();
  }
  IEnumerator Run(){
   bool wide=Environment.GetCommandLineArgs().Contains("-r17Wide");var game=EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));game.GetType().GetMethod("SetCustomResolution",Private).Invoke(game,new object[]{new Vector2(1600,wide?728:900),"Right-hand style R17"});yield return Wait(20);lobby.DesignPreviewClock=100;WardrobePackService.RespectPreviewAvailability=false;StartFilm();
   WardrobePresets.Use(0);foreach(string title in new[]{"立直棒-胜利誓约","和牌-咒层界・恶念祝祭","立直-英灵的典仪","鸣牌指示-雷驰电掣"}){var item=WardrobeCatalog.Data.items.Single(i=>i.name==title);WardrobePresets.Set(1,item.category,item.id);}lobby.PreviewWardrobe("stick");yield return Wait(16);yield return Press("dress-preset-1");Geometry("dorm-select");yield return ButtonPixels("dress-preset-use");Check(buttonSaturation>.35f,"unused preset displays original gold button");yield return Shot("dorm-select");yield return Film("宿舍 · 右图原版布局、原尺寸滚动分页与金色按钮",2);
   yield return Press("dress-preset-use");Check(WardrobePresets.Active==1,"dorm preset activates");yield return ButtonPixels("dress-preset-use");Check(buttonSaturation>.35f,"active preset retains original gold appearance");yield return Shot("dorm-active");yield return Film("宿舍 · 使用中保持右图金色样式",1);
   Set(lobby,"dormPresetScroll",new Vector2(0,2000));yield return Wait(4);yield return Press("dress-preset-9");Check((int)Field(lobby,"dressPreset")==9&&WardrobePresets.Active==1,"dorm scroll reaches preset ten without wearing it");Geometry("dorm-ten");yield return Shot("dorm-ten");
   Set(lobby,"dormPresetScroll",Vector2.zero);yield return Wait(4);yield return Press("dress-preset-1");Set(lobby,"dressScroll",new Vector2(0,8*130));yield return Wait(4);yield return Press("dress-category-tileBack");yield return Press("dress-eye");Check((bool)Field(lobby,"dressEye"),"dorm preview still opens");yield return Press("dress-preview-close");
   Set(lobby,"dormOpen",false);var room=Room();client.ShowValidationFixture(room);yield return Wait(8);yield return Press("room-customize");yield return Press("room-tab-wardrobe");yield return Press("room-preset-2");Geometry("room-select");yield return ButtonPixels("room-preset-use");Check(buttonSaturation>.35f,"room uses the same gold inactive button");yield return Shot("room-select");yield return Film("房间装扮 · 共用右图原版布局与紧凑图标",2);
   yield return Press("room-preset-use");Check(WardrobePresets.Active==2&&client.ValidationRequests.Last().op=="character","room preset use still publishes selection");yield return ButtonPixels("room-preset-use");Check(buttonSaturation>.35f,"room active preset retains original gold appearance");yield return Press("room-preset-1");yield return Press("room-preset-use");yield return Shot("room-active");
   Set(lobby,"roomPresetScroll",new Vector2(0,2000));yield return Wait(4);yield return Press("room-preset-9");Check((int)Field(lobby,"dressPreset")==9,"room list scrolls to preset ten");Geometry("room-ten");yield return Shot("room-ten");
   Set(lobby,"roomCategoryScroll",new Vector2(0,8*130));yield return Wait(4);yield return Press("room-category-tileBack");yield return Press("room-item-preview");Check((bool)Field(lobby,"dressEye"),"room static preview still opens");yield return Press("dress-preview-close");yield return Press("room-customize-close");
   room=Room(1);client.ShowValidationFixture(room);lobby.DesignPreviewClock=110;yield return Wait(8);client.ValidationCaptureRequests=false;server=new RightStyleR17LoopbackServer(output);Reply(room);yield return ButtonPixels("room-customize");string gold=buttonHash;goldFraction=buttonGoldFraction;Check(buttonSaturation>.35f&&goldFraction>.5f,"idle customize button is gold");
   for(int i=1;i<4;i++){
    var next=Room(i+1);next.version=i;Reply(next);yield return Dispatch("bot"+i);yield return PendingMembership("addBot",gold);Check(client.State.players.Length==i+1,"addBot response updates actual room: "+(i+1));
   }
   yield return Shot("three-bots-added");var afterKick=Room(3);afterKick.version=4;Reply(afterKick);yield return Dispatch("kick3");yield return PendingMembership("kick",gold);Check(client.State.players.Length==3,"kick response removes bot");
   var four=Room(4);four.version=5;Reply(four);yield return Dispatch("bot3");Check(client.Busy,"second addBot request starts");yield return Press("room-customize");Check(lobby.ReviewRoomCustomizationOpen,"customization opens during real addBot HTTP request");int roleIndex=Array.FindIndex(CharacterRoster.Ordered(installedOnly:true),r=>r.key=="feilun");lobby.ReviewRoomRoleScroll(roleIndex/3*270);yield return Wait(4);yield return Press("room-role-feilun");Check((bool)Field(client,"characterSelectionDirty"),"appearance selected during membership request is queued");
   server.Release();yield return UntilIdle();float end=Time.realtimeSinceStartup+8;while(!server.Has("character")&&Time.realtimeSinceStartup<end)yield return null;Check(server.Has("character"),"queued appearance reaches actual HTTP server");yield return UntilIdle();Check(server.Bodies.Any(b=>b.Contains("\"op\":\"character\"")&&b.Contains("\"character\":\"feilun\"")),"queued request retains selected character");yield return Shot("customize-during-add");yield return Film("新增电脑等待中仍可调整外观，改选在请求后自动同步",1);
   yield return Press("room-customize-close");yield return UntilIdle();var preparing=Room(4);preparing.version=6;preparing.resourceSetup=new ResourceSetupView{revision=87};Reply(preparing);client.LobbyCommand("start");yield return Wait(2);Check(client.CommandBusy&&client.RoomCustomizationBlocked&&!lobby.ReviewRoomCustomizationAllowed,"actual prepareResources request still locks appearance");yield return ButtonPixels("room-customize");Check(buttonHash!=gold,"real preparation uses disabled button");server.Release();yield return UntilIdle();Check(client.State.resourceSetup?.revision==87&&!lobby.ReviewRoomCustomizationAllowed,"resource preparation stays locked after reply");Check(server.Has("prepareResources"),"start uses actual resource preparation transport");
   File.WriteAllLines(output+"/http-requests.jsonl",server.Bodies);server.Dispose();server=null;
  }
 }

 public sealed class RightStyleR17LoopbackServer:IDisposable {
  readonly System.Net.Sockets.TcpListener listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,8765);
  readonly System.Threading.Thread thread;readonly List<string> bodies=new List<string>();readonly System.Threading.ManualResetEventSlim gate=new System.Threading.ManualResetEventSlim(false);readonly string log;volatile bool stopped;public volatile string Reply;
  public string[] Bodies {get{lock(bodies)return bodies.ToArray();}}
  public bool Has(string op)=>Bodies.Any(b=>b.Contains("\"op\":\""+op+"\""));
  public RightStyleR17LoopbackServer(string directory){log=directory+"/http-transport.txt";listener.Start();thread=new System.Threading.Thread(Serve){IsBackground=true};thread.Start();}
  void Serve(){while(!stopped){try{using(var socket=listener.AcceptTcpClient()){socket.ReceiveTimeout=5000;using(var stream=socket.GetStream()){
   var bytes=new List<byte>();while(bytes.Count<65536){int b=stream.ReadByte();if(b<0)break;bytes.Add((byte)b);int n=bytes.Count;if(n>=4&&bytes[n-4]==13&&bytes[n-3]==10&&bytes[n-2]==13&&bytes[n-1]==10)break;}
   string headers=System.Text.Encoding.ASCII.GetString(bytes.ToArray());File.AppendAllText(log,headers);
   if(headers.IndexOf("100-continue",StringComparison.OrdinalIgnoreCase)>=0){var provisional=System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");stream.Write(provisional,0,provisional.Length);}
   var match=System.Text.RegularExpressions.Regex.Match(headers,@"Content-Length:\s*(\d+)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);int length=match.Success?int.Parse(match.Groups[1].Value):0;
   var body=new byte[length];int offset=0;while(offset<length){int n=stream.Read(body,offset,length-offset);if(n<=0)break;offset+=n;}
   string json=System.Text.Encoding.UTF8.GetString(body);lock(bodies)bodies.Add(json);File.AppendAllText(log,json+"\n");
   bool held=json.Contains("\"op\":\"addBot\"")||json.Contains("\"op\":\"kick\"")||json.Contains("\"op\":\"prepareResources\"");
   if(held){if(!gate.Wait(14000))File.AppendAllText(log,"GATE TIMEOUT\n");}else System.Threading.Thread.Sleep(150);
   var response=System.Text.Encoding.UTF8.GetBytes(Reply??"{\"ok\":true}");var header=System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: "+response.Length+"\r\nConnection: close\r\n\r\n");stream.Write(header,0,header.Length);stream.Write(response,0,response.Length);gate.Reset();
  }}}catch(Exception e){if(stopped)return;File.AppendAllText(log,e.ToString()+"\n");}}}
  public void Release()=>gate.Set();
  public void Dispose(){stopped=true;gate.Set();listener.Stop();}
 }
}
