using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace YunJian.Riichi {
    public sealed partial class LobbyController {
        sealed class DressCategory {
            public string key,name,icon,hint;
            public DressCategory(string key,string name,string icon,string hint){this.key=key;this.name=name;this.icon=icon;this.hint=hint;}
        }
        static readonly DressCategory[] dressCategories={
            new DressCategory("stick","立直棒","slot_liqibang","指定立直棒的样式"),
            new DressCategory("winEffect","和牌特效","slot_hule","指定和牌时的特效样式"),
            new DressCategory("riichiEffect","立直特效","slot_liqi","指定立直时的特效样式"),
            new DressCategory("callout","鸣牌指示","slot_effect_tip","指定鸣牌指示的特效样式"),
            new DressCategory("hand","手的样式","slot_hand","指定使用的手的样式"),
            new DressCategory("music","立直音乐","liqibgm_0","指定立直之后的音乐"),
            new DressCategory("headFrame","头像框","slot_head_frame","默认头像框"),
            new DressCategory("cloth","桌布","slot_desktop","默认桌布"),
            new DressCategory("tileBack","牌背","slot_hule","默认牌背"),
            new DressCategory("tileFace","牌面","slot_mjpface","默认牌面"),
            new DressCategory("lobbyBackground","大厅背景","slot_hule","庭院")
        };
        // The category list sits between the preset title and the "使用" button.
        const float DressPitch=130.2f,DressViewTop=304.8f,DressViewHeight=570,DressRowWidth=612.99f;
        const float DormPanelTop=146.8f,DormPanelHeight=892;
        // Use the original right-hand reference layout and scrollable preset tabs.
        const float DressPresetColumn=229,DressPresetPitch=105.42f,DressPresetHeight=102;
        static string DownloadCardProgress(float progress){
            if(progress>=1)return "校验中";
            return "下载中 "+Mathf.FloorToInt(Mathf.Clamp01(progress)*100)+"%";
        }
        void DownloadCardBand(Rect card,string text){
            var band=new Rect(card.x+4,card.yMax-43,card.width-8,38);
            var style=CText(21,TextAnchor.MiddleCenter,true);
            style.wordWrap=false;
            NativePanel.Box(band,new Color(0,0,0,.7f));
            Label(band,text,style,CharacterGold);
        }
        WardrobeItem[] DressEntries()
        {
            var defaultItem=WardrobePackService.Fallback(dressCategory);
            return WardrobeCatalog.Items(dressCategory)
                .OrderBy(item=>item==defaultItem?0:WardrobePackService.Installed(item.id)?1:2)
                .ToArray();
        }
        readonly Dictionary<string,string> dressDraft=new Dictionary<string,string>();
        readonly Dictionary<string,Material> dressSlices=new Dictionary<string,Material>();
        readonly WardrobeMotionPreview dressMotion=new WardrobeMotionPreview();
        readonly WardrobeTablePreview dressTable=new WardrobeTablePreview();
        readonly CharacterPaneDrag dressDrag=new CharacterPaneDrag();
        readonly CharacterPaneDrag dressItemDrag=new CharacterPaneDrag();
        Vector2 dressItemScroll;bool dressItemRailDragging;float dressItemRailGrab;
        Vector2 dressScroll;Rect dressSliceClip;bool dressEye;string dressCategory="stick";float dressPreviewBegan;AudioSource dressAudio;GameObject dressResourceLease;
#if UNITY_EDITOR
        float dressReviewAge=-1;
#endif
        void EquipDressItem(string category,string id){
            var item=WardrobeCatalog.Find(id);if(item==null||item.category!=category||!WardrobePackService.Installed(id))return;
            // Edits go to the preset being viewed; only the active preset is worn immediately.
            WardrobePresets.Set(DressPreset,category,id);dressDraft[category]=id;StopDressPreview();
        }
        int dressPreset=-1;int DressPreset=>dressPreset<0?WardrobePresets.Active:dressPreset;
        void LoadPresetDraft(int preset){
            dressPreset=preset;dressDraft.Clear();
            foreach(var i in WardrobeCatalog.Data.items)if(!dressDraft.ContainsKey(i.category))dressDraft[i.category]=WardrobePresets.Id(preset,i.category);
        }
        static bool DressCanPreview(string category)=>true;
        // Null or empty: the viewed preset leaves this category at its default item.
        string DraftId(string key)=>dressDraft.TryGetValue(key,out var id)&&!string.IsNullOrEmpty(id)?id:null;
        WardrobeItem Draft(string key){var id=DraftId(key);var item=id!=null?WardrobeCatalog.Find(key=="hand"?WardrobeCatalog.CanonicalHand(id):id):null;return item!=null&&WardrobePackService.Installed(item.id)?item:WardrobePackService.Fallback(key);}
        void OpenWardrobe(){
            StopDressPreview();WardrobePresets.SyncActive();LoadPresetDraft(WardrobePresets.Active);
            dressEye=false;dressCategory="stick";dressScroll=dressItemScroll=Vector2.zero;dressItemDrag.Reset();dressItemRailDragging=false;SetDormPage(DormView.Wardrobe);
        }
        void StopDressPreview(){dressTable.Hide();dressMotion.Hide();if(dressAudio!=null)dressAudio.Stop();if(dressResourceLease!=null)Destroy(dressResourceLease);dressResourceLease=null;if(PlaylistAudio.Active!=null)PlaylistAudio.Active.ExternalAudition=false;}
        Font wardrobeNameFont;
        bool wardrobeNameFontResolved;
        GUIStyle WardrobeNameText(int size,TextAnchor align=TextAnchor.MiddleCenter){
            if(!wardrobeNameFontResolved){
                var installed=Font.GetOSInstalledFontNames();
                var family=new[]{"Noto Sans CJK SC","Noto Sans SC","Microsoft YaHei UI","Microsoft YaHei","SimHei"}
                    .FirstOrDefault(name=>installed.Contains(name,StringComparer.OrdinalIgnoreCase));
                if(family!=null)wardrobeNameFont=Font.CreateDynamicFontFromOSFont(family,size);
                wardrobeNameFontResolved=true;
            }
            var style=CText(size,align);
            style.font=wardrobeNameFont??body;
            return style;
        }
        void DisposeWardrobe(){if(DressTableOpen)FinishDressTable();StopDressPreview();dressMotion.Dispose();if(wardrobeNameFont!=null)Destroy(wardrobeNameFont);foreach(var m in dressSlices.Values)Destroy(m);dressSlices.Clear();}
        void TickWardrobePreview(){
            if(!dressEye)return;
            var item=Draft(dressCategory);if(item==null)return;if(dressCategory=="hand")item=WardrobeRuntime.ResolveHand(item,CurrentCharacter.key);
            float age=Time.unscaledTime-dressPreviewBegan;
#if UNITY_EDITOR
            if(dressReviewAge>=0)age=dressReviewAge;
#endif
            if(item.standardStick||item.HasModel||!string.IsNullOrEmpty(item.effect)||!string.IsNullOrEmpty(item.nativeEffect)||!string.IsNullOrEmpty(item.motion))dressMotion.Tick(item,age);
        }
        void SelectDressCategory(string key){
            StopDressPreview();dressCategory=key;dressEye=false;dressItemScroll=Vector2.zero;dressItemDrag.Reset();dressItemRailDragging=false;int i=Array.FindIndex(dressCategories,c=>c.key==key);
            float top=i*DressPitch;if(top<dressScroll.y)dressScroll.y=top;else if(top+150>dressScroll.y+DressViewHeight)dressScroll.y=top+150-DressViewHeight;
            dressScroll.y=Mathf.Clamp(dressScroll.y,0,dressCategories.Length*DressPitch+12-DressViewHeight);
        }
        void ToggleDressEye(){
            if(!DressCanPreview(dressCategory)){dressEye=false;StopDressPreview();return;}
            if(DressNeedsTable(dressCategory)){dressEye=false;StopDressPreview();OpenDressTable(dressCategory);return;}
            dressEye=!dressEye;StopDressPreview();dressPreviewBegan=Time.unscaledTime;
#if UNITY_EDITOR
            dressReviewAge=-1;
#endif
            var item=Draft(dressCategory);if(dressEye&&!string.IsNullOrEmpty(item?.audio)){
                if(dressAudio==null){dressAudio=gameObject.AddComponent<AudioSource>();dressAudio.playOnAwake=false;dressAudio.spatialBlend=0;}
                dressResourceLease=new GameObject("Wardrobe music preview lifetime");WardrobePackService.Lease(item.audio,dressResourceLease);dressAudio.clip=WardrobePackService.Asset<AudioClip>(item.audio);dressAudio.volume=AppPreferences.Gain(1);dressAudio.loop=true;dressAudio.Play();if(PlaylistAudio.Active!=null)PlaylistAudio.Active.ExternalAudition=true;
            }
        }
        void DressImage(Rect r,string path,ScaleMode mode=ScaleMode.ScaleToFit){var t=WardrobeCatalog.Texture(path);if(t!=null)GUI.DrawTexture(r,t,mode,true);}
        void WImage(Rect r,string key,ScaleMode mode=ScaleMode.StretchToFill)=>DressImage(r,"Majsoul/Wardrobe/UI/"+key,mode);
        void WSlice(Rect r,string key,float desaturate=0){
            if(Event.current.type!=EventType.Repaint)return;var t=WardrobeCatalog.Texture("Majsoul/Wardrobe/UI/"+key);if(t==null)return;var b=WardrobeCatalog.Ui(key)?.border;
            if((b==null||b.All(v=>v==0))&&desaturate<=0){GUI.DrawTexture(r,t,ScaleMode.StretchToFill,true);return;}if(b==null)b=new float[4];
            // One quad avoids joins between separately blended sliced GUI draws.
            string id=key+"/"+r.width+"/"+r.height+"/"+desaturate;
            if(!dressSlices.TryGetValue(id,out var m)){
                m=new Material(Resources.Load<Shader>("Majsoul/Wardrobe/NineSlice")){mainTexture=t};m.SetVector("_Border",new Vector4(b[0],b[1],b[2],b[3]));m.SetVector("_SourceSize",new Vector4(t.width,t.height,0,0));m.SetVector("_TargetSize",new Vector4(r.width,r.height,0,0));dressSlices[id]=m;
            }
            var visible=r;var uv=new Rect(0,0,1,1);
            if(dressSliceClip.width>0){
                visible=Rect.MinMaxRect(Mathf.Max(r.xMin,dressSliceClip.xMin),Mathf.Max(r.yMin,dressSliceClip.yMin),Mathf.Min(r.xMax,dressSliceClip.xMax),Mathf.Min(r.yMax,dressSliceClip.yMax));
                if(visible.width<=0||visible.height<=0)return;
                uv=new Rect((visible.x-r.x)/r.width,1-(visible.yMax-r.y)/r.height,visible.width/r.width,visible.height/r.height);
            }
            m.SetFloat("_Desaturate",desaturate);m.SetColor("_Tint",GUI.color);Graphics.DrawTexture(visible,t,uv,0,0,0,0,Color.white,m);
        }
        void DressTabs(float right,bool wardrobe){
            // Native page: 38.53px overlap and 45px right inset.
            float deco=right-45-284,character=deco-245.47f;
            if(wardrobe){WImage(new Rect(character,66.8f,284,84),"tab_gray3");WSlice(new Rect(deco,66.8f,284,84),"tab_bright2");}
            else{WImage(new Rect(deco,66.8f,284,84),"tab_gray3");WSlice(new Rect(character,66.8f,284,84),"tab_bright2");}
            Label(new Rect(character+64.5f,86.7f,180,64),"角色",CText(42,TextAnchor.MiddleCenter,true),wardrobe?CharacterGold:new Color(.2f,.1f,.04f));Label(new Rect(deco+64.5f,86.7f,180,64),"装扮",CText(42,TextAnchor.MiddleCenter,true),wardrobe?new Color(.2f,.1f,.04f):CharacterGold);
            if(Hit(new Rect(character,67,245.47f,84),"dress-role")&&wardrobe){StopDressPreview();SetDormPage(DormView.Select);}
            if(Hit(new Rect(deco,67,284,84),"dress-tab")&&!wardrobe)OpenWardrobe();
        }
        void DressCorners(Rect r){
            float s=30;var t=WardrobeCatalog.Texture("Majsoul/Wardrobe/UI/select_corner");if(t==null)return;
            GUI.DrawTextureWithTexCoords(new Rect(r.x-5,r.y-5,s,s),t,new Rect(0,0,1,1));GUI.DrawTextureWithTexCoords(new Rect(r.xMax-s+5,r.y-5,s,s),t,new Rect(1,0,-1,1));GUI.DrawTextureWithTexCoords(new Rect(r.x-5,r.yMax-s+5,s,s),t,new Rect(0,1,1,-1));GUI.DrawTextureWithTexCoords(new Rect(r.xMax-s+5,r.yMax-s+5,s,s),t,new Rect(1,1,-1,-1));
        }
        void DrawDormDressTransition(){
            bool toDress=dormView==DormView.Wardrobe;float t=Mathf.Clamp01((Now-pageBegan)/PageDuration),q=Mathf.SmoothStep(0,1,t);
            var role=new Rect(width-1016,DormPanelTop,766,DormPanelHeight);var dress=RoomCustomizationLayout.WardrobeFrame(width);
            var frame=InterpolateRect(toDress?role:dress,toDress?dress:role,q);
            var color=GUI.color;bool enabled=GUI.enabled;GUI.enabled=false;
            float portrait=toDress?1-Mathf.SmoothStep(0,1,t/.7f):Mathf.SmoothStep(0,1,t);
            GUI.color=new Color(color.r,color.g,color.b,color.a*portrait);
            var skin=CurrentOutfit;DrawDormPortrait(skin,DormPortrait(skin));DrawDormLeftButtons();DrawCharacterNameplate();
            GUI.color=color;Tint(new Rect(frame.x+15,frame.y+14,frame.width-30,frame.height-28),new Color(.015f,.012f,.028f,.91f));WSlice(frame,"bg_bound");
            float outgoing=1-Mathf.Clamp01(t/.36f),incoming=Mathf.Clamp01((t-.65f)/.35f);
            GUI.color=new Color(color.r,color.g,color.b,color.a*(toDress?outgoing:incoming));if(GUI.color.a>.001f)DrawDormCards(false);
            GUI.color=new Color(color.r,color.g,color.b,color.a*(toDress?incoming:outgoing));if(GUI.color.a>.001f)DrawWardrobe(false);
            GUI.color=color;DressTabs(frame.xMax,toDress);GUI.enabled=enabled;
        }
        void DrawWardrobe(bool shell=true,bool inRoom=false){
            roomDressLayout??=new RoomCustomizationLayout();roomDressLayout.Place(width,true);var ui=roomDressLayout;var outer=ui.Frame;
#if UNITY_EDITOR
            ReviewDormFrame=outer;ReviewWardrobeUi.frame=outer;
#endif
            if(shell){
                ui.Draw("");ui.Draw("mask");ui.Draw("bound");
                ui.Draw("btn_tab/btn_char",alternate:1);ui.Draw("btn_tab/btn_deco",alternate:0);
                RoomText("btn_tab/btn_char/Text","角色",42,CharacterGold);RoomText("btn_tab/btn_deco/Text","装扮",42,new Color(.2f,.1f,.04f));
                if(Hit(ui.Rect("btn_tab/btn_char"),"dress-role")){StopDressPreview();SetDormPage(DormView.Select);}
            }
            var presets=ui.Rect("page_deco/Scroll View/Viewport");
            if(inRoom)DrawWardrobePresetList(presets,ref roomPresetScroll,roomPresetDrag,"room-preset-");
            else DrawWardrobePresetList(presets,ref dormPresetScroll,dormPresetDrag,"dress-preset-");
            DrawWardrobePresetName(ui.Rect("page_deco/btn_edit_name"));
            DrawWardrobePresetUse(ui.Rect("page_deco/btn_use"),inRoom?"room-preset-use":"dress-preset-use",inRoom);
            DrawWardrobeCategories(inRoom);
            var pane=ui.Rect("page_deco/PagePreview");ui.Draw("page_deco/PagePreview");
            if(inRoom)DrawWardrobeItems(pane,ref roomItemScroll,roomItemDrag,"room-item-","room-item-preview",true);
            else DrawWardrobeItems(pane,ref dressItemScroll,dressItemDrag,"dress-item-","dress-eye",false);
#if UNITY_EDITOR
            ReviewWardrobeUi.presets=presets;ReviewWardrobeUi.categories=ui.Rect("page_deco/ContainerEffect/Viewport");
#endif
        }
        void DrawWardrobeCategories(bool inRoom){
            var ui=roomDressLayout;var view=ui.Rect("page_deco/ContainerEffect/Viewport");
            if(inRoom)RoomScroll(view,dressCategories.Length*DressPitch,ref roomCategoryScroll,roomCategoryDrag,offset=>DrawWardrobeCategoryRows(view,offset,true));
            else RoomScroll(view,dressCategories.Length*DressPitch,ref dressScroll,dressDrag,offset=>DrawWardrobeCategoryRows(view,offset,false));
        }
        void DrawWardrobeCategoryRows(Rect view,Vector2 offset,bool inRoom){
            var ui=roomDressLayout;const string root="page_deco/ContainerEffect/Viewport/Content/slot0/bg";
            for(int i=0;i<dressCategories.Length;i++){
                var category=dressCategories[i];var delta=offset+new Vector2(0,i*DressPitch);var row=ui.Rect(root,delta);if(row.yMax<0||row.y>view.height)continue;
                ui.Draw(root,delta);ui.Draw(root+"/line",delta);RoomText(root+"/title",category.name,32,CharacterGold,delta);
                var item=Draft(category.key);Label(ui.Rect(root+"/desc",delta),item?.name??category.hint,WardrobeNameText(27,TextAnchor.MiddleLeft),CharacterGold);
                DressImage(ui.Rect(root+"/icon",delta),item?.icon??"Majsoul/Wardrobe/UI/"+category.icon);
                if(category.key==dressCategory)ui.Draw(root+"/chosen",delta);
                if(Hit(row,(inRoom?"room-category-":"dress-category-")+category.key)){
                    StopDressPreview();dressCategory=category.key;dressEye=false;
                    if(inRoom){roomItemScroll=Vector2.zero;roomItemDrag.Reset();}else{dressItemScroll=Vector2.zero;dressItemDrag.Reset();}
                }
            }
        }
        string dressPresetNotice;float dressPresetNoticeAt=-10;
        void DressPresetNotice(string text){dressPresetNotice=text;dressPresetNoticeAt=Now;}
        void DressItemRail(Rect view,float content,ref Vector2 scroll){
            float max=Mathf.Max(0,content-view.height);if(max<=0)return;var rail=new Rect(view.xMax+7,view.y+6,6.4f,view.height-12);var hit=new Rect(rail.x-17,rail.y-8,40,rail.height+16);var ev=Event.current;int control=GUIUtility.GetControlID("dress-item-rail".GetHashCode(),FocusType.Passive);
            float top=rail.y+Mathf.Clamp01(scroll.y/max)*(rail.height-34);
            if(GUI.enabled&&ev.type==EventType.MouseDown&&hit.Contains(ev.mousePosition)){dressItemRailDragging=true;dressItemRailGrab=Mathf.Abs(ev.mousePosition.y-top-17)<25?ev.mousePosition.y-top:17;GUIUtility.hotControl=control;}
            if(dressItemRailDragging){if(ev.type==EventType.MouseDown||ev.type==EventType.MouseDrag){scroll.y=max*Mathf.Clamp01((ev.mousePosition.y-rail.y-dressItemRailGrab)/(rail.height-34));ev.Use();}else if(ev.rawType==EventType.MouseUp){dressItemRailDragging=false;GUIUtility.hotControl=0;ev.Use();}}
            CImage(rail,"ss_slidebar");CImage(new Rect(rail.center.x-17,rail.y+Mathf.Clamp01(scroll.y/max)*(rail.height-34),34,34),"ss_slidebtn");
        }
        void DrawDressPreview(Rect pane,WardrobeItem item){
            var area=new Rect(pane.x+24,pane.y+110,pane.width-48,pane.height-132);
            var caption=new Rect(area.x+20,area.yMax-91,area.width-40,72);
            var close=new Rect(area.xMax-66,area.y+20,38,38);WImage(close,"preview_close",ScaleMode.ScaleToFit);if(Hit(new Rect(close.x-7,close.y-7,52,52),"dress-preview-close")){dressEye=false;StopDressPreview();return;}
            if(item.category=="headFrame"){
                var head=new Rect(area.center.x-93,area.center.y-112,186,186);var role=CharacterRoster.Active;var t=CharacterRoster.ListPortrait(CharacterRoster.Find(role.character),role.skin);CImage(head,"kuangbg");if(t!=null)GUI.DrawTexture(new Rect(head.x-1,head.y-1,head.width+2,head.height+2),t,ScaleMode.ScaleAndCrop,true);
                if(item.id=="headframe_default")CImage(head,"kuangbound");else DressImage(WardrobeCatalog.AvatarFrameRect(head,item),item.texture);
            }else if(item.category=="lobbyBackground"){
                var picture=new Rect(area.center.x-240,area.y+44,480,480);DressImage(picture,string.IsNullOrEmpty(item.preview)?item.texture:item.preview);caption=new Rect(picture.center.x-300,picture.y+464.5f,600,100);
            }else if(item.category=="cloth"||item.category=="tileBack"||item.category=="tileFace"){
                var board=new Rect(area.center.x-240,area.y+42,480,480);var cloth=Draft("cloth");DressImage(board,string.IsNullOrEmpty(cloth.preview)?cloth.texture:cloth.preview);
                var strip=Draft(item.category=="tileFace"?"tileFace":"tileBack");DressImage(new Rect(board.x+9.75f,board.y+11.1f,229.5f,69),strip.preview);caption=new Rect(board.center.x-300,board.y+464.5f,600,100);
            }else if(item.category=="music"){
                DressImage(new Rect(area.center.x-112,area.center.y-144,224,224),item.icon);Label(new Rect(area.x+30,area.center.y+108,area.width-60,48),"试听中",CText(28),CharacterGold);
            }else if(dressMotion.Image!=null)dressMotion.Draw(new Rect(area.center.x-265,area.y+8,530,530));
            Label(caption,item.name,WardrobeNameText(32),CharacterGold);
        }
#if UNITY_EDITOR
        public void PreviewWardrobe(string category="stick"){PreviewDorm("yiji",400101);OpenWardrobe();SelectDressCategory(category);ReviewSettleDorm();}
        public void PreviewWardrobeCategory(string category)=>SelectDressCategory(category);
        public void PreviewWardrobeAge(float age){dressReviewAge=age;}
        public string PreviewWardrobeDiagnostics()=>dressMotion.Describe();
        public void PreviewWardrobeGridOffset(float y){dressItemScroll.y=y;}
        public string[] ReviewWardrobeOrder=>DressEntries().Select(i=>i.id).ToArray();
        public Rect ReviewDormFrame{get;private set;}
        public float ReviewLayoutWidth=>width;
        public float PreviewWardrobeGridScroll=>dressItemScroll.y;
        public void PreviewWardrobeForRole(string role,int skin,string category="hand"){PreviewDorm(role,skin);OpenWardrobe();SelectDressCategory(category);ReviewSettleDorm();}
#endif
    }
}

