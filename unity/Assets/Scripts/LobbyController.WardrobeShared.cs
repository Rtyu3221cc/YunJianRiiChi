using System;
using UnityEngine;

namespace YunJian.Riichi {
    public sealed partial class LobbyController {
        Vector2 dormPresetScroll;readonly CharacterPaneDrag dormPresetDrag=new CharacterPaneDrag();
        const float WardrobeCardSize=140,WardrobeColumnPitch=163,WardrobeRowPitch=163;
#if UNITY_EDITOR
        public sealed class WardrobeUiReview {public Rect frame,presets,categories,pane,title,eye,view,use,name;public readonly System.Collections.Generic.Dictionary<string,Rect> cards=new System.Collections.Generic.Dictionary<string,Rect>();}
        public readonly WardrobeUiReview ReviewWardrobeUi=new WardrobeUiReview();
#endif
        void DrawWardrobePresetList(Rect view,ref Vector2 scroll,CharacterPaneDrag drag,string prefix){
            var ui=roomDressLayout;const string root="page_deco/Scroll View/Viewport/ContainerSaves/tab";
            RoomScroll(view,WardrobePresets.Count*DressPresetPitch,ref scroll,drag,offset=>{
                for(int i=0;i<WardrobePresets.Count;i++){
                    var delta=offset+new Vector2(0,i*DressPresetPitch);var r=ui.Rect(root,delta);if(r.yMax<0||r.y>view.height)continue;
                    bool selected=i==DressPreset;ui.Draw(root+(selected?"/Img_BgSelected":"/Img_Bg"),delta);
                    RoomText(root+"/Text_Name",(i+1).ToString(),36,selected?new Color(.2f,.1f,.04f):CharacterGold,delta);
                    if(i==WardrobePresets.Active)ui.Draw(root+"/Img_Using",delta);
                    if(Hit(r,prefix+i)&&i!=DressPreset){LoadPresetDraft(i);dressEye=false;StopDressPreview();}
                }
            });
        }
        void DrawWardrobePresetName(Rect r){
            roomDressLayout.Draw("page_deco/btn_edit_name");Label(r,WardrobePresets.Name(DressPreset),CText(36,TextAnchor.MiddleCenter,true),CharacterGold);
#if UNITY_EDITOR
            ReviewWardrobeUi.name=r;
#endif
        }
        void DrawWardrobePresetUse(Rect r,string id,bool publish){
            bool wearing=DressPreset==WardrobePresets.Active;roomDressLayout.Draw("page_deco/btn_use");
            Label(r,wearing?"使用中":"使用",CText(40,TextAnchor.MiddleCenter,true),new Color(.25f,.14f,.06f));
            if(Hit(r,id,!wearing)){
                int skipped=WardrobePresets.Use(DressPreset);StopDressPreview();dressEye=false;LoadPresetDraft(DressPreset);
                if(skipped>0)DressPresetNotice(skipped+" 件未下载的装扮保持原样。");if(publish)client.PublishCharacterSelection();
            }
            if(dressPresetNotice!=null&&Now-dressPresetNoticeAt<3)Label(new Rect(r.center.x-356,r.yMax+2,712,28),dressPresetNotice,CText(21),new Color(.9f,.9f,.94f));
#if UNITY_EDITOR
            ReviewWardrobeUi.use=r;
#endif
        }
        static bool RoomCanPreviewWardrobe(string category)=>category=="headFrame"||category=="cloth"||category=="tileBack"||category=="tileFace"||category=="lobbyBackground";
        void DrawWardrobeItems(Rect pane,ref Vector2 scroll,CharacterPaneDrag drag,string itemPrefix,string eyeId,bool inRoom){
            var ui=roomDressLayout;var entries=DressEntries();var category=Array.Find(dressCategories,c=>c.key==dressCategory);
            ui.Draw("page_deco/PagePreview/line");var title=ui.Rect("page_deco/PagePreview/title");Label(title,category.name,CText(40,TextAnchor.MiddleCenter,true),CharacterGold);
            var eye=ui.Rect("page_deco/PagePreview/btn_preview");
            if(entries.Length>0&&(!inRoom||RoomCanPreviewWardrobe(dressCategory))){ui.Draw("page_deco/PagePreview/btn_preview");if(Hit(eye,eyeId))ToggleDressEye();}
#if UNITY_EDITOR
            ReviewWardrobeUi.pane=pane;ReviewWardrobeUi.title=title;ReviewWardrobeUi.eye=eye;ReviewWardrobeUi.cards.Clear();
#endif
            if(entries.Length==0){WImage(new Rect(pane.center.x-88,pane.center.y-69,176,138),"noinfo",ScaleMode.ScaleToFit);return;}
            if(dressEye){DrawDressPreview(pane,Draft(dressCategory));return;}
            var view=ui.Rect("page_deco/PagePreview/page_item/Scroll View/Viewport");const string root="page_deco/PagePreview/page_item/Scroll View/Viewport/Content/templete";
            float pitch=dressCategory=="hand"?195:WardrobeRowPitch;
            RoomScroll(view,Mathf.CeilToInt(entries.Length/4f)*pitch,ref scroll,drag,offset=>{
                for(int i=0;i<entries.Length;i++){
                    var item=entries[i];var delta=offset+new Vector2(i%4*WardrobeColumnPitch,i/4*pitch);var card=ui.Rect(root+"/btn",delta);if(card.yMax<0||card.y>view.height)continue;
                    ui.Draw(root+"/btn/bg",delta);DressImage(ui.Rect(root+"/btn/icon",delta),item.icon);ui.Draw(root+"/btn/bound",delta);
                    if(Draft(dressCategory)?.id==item.id)DressCorners(new Rect(card.x-3,card.y-3,card.width+6,card.height+6));
                    bool installed=WardrobePackService.Installed(item.id);
                    if(!installed){var service=WardrobePackService.Instance;string status=service.TryGetItemDownloadProgress(item.id,out float progress)?DownloadCardProgress(progress):service.ItemQueued(item.id)?"等待下载":"下载 "+CharacterResourceUi.Size(WardrobePackService.DownloadBytes(new[]{item.id}));DownloadCardBand(card,status);}
                    if(Hit(card,itemPrefix+item.id)){
                        if(installed){EquipDressItem(dressCategory,item.id);if(inRoom)client.PublishCharacterSelection();}
                        else{string key=dressCategory;WardrobeResourceUi.Current.Ask(item.id,id=>{EquipDressItem(key,id);if(inRoom)client.PublishCharacterSelection();});}
                    }
                    if(dressCategory=="hand")Label(new Rect(card.x-15,card.yMax+6,card.width+30,38),item.name,WardrobeNameText(25),CharacterGold);
#if UNITY_EDITOR
                    ReviewWardrobeUi.cards[item.id]=card;
#endif
                }
            });
#if UNITY_EDITOR
            ReviewWardrobeUi.view=view;
#endif
        }
    }
}
