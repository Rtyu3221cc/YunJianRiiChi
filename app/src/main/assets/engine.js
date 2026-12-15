/* LAN Riichi room controller. Runs only on the host, never on guest pages. */
(function(g){
'use strict';
const M=g.Majiang, copy=x=>JSON.parse(JSON.stringify(x)), norm=p=>p.slice(0,2).replace('0','5');
const RULE=M.rule({'カンドラ後乗せ':false,'リーチ後暗槓許可レベル':1});
function check(ok,msg){if(!ok)throw Error(msg)}
// AI outfits never include the hand: AI players keep the default human hand.
const BOT_WARDROBE=['stick','riichiEffect','winEffect','headFrame'];
const PRESENT_MS={riichiDiscard:3200,'riichi-stick':1300,pon:1600,chi:1600,kan:1600,ankan:1600,kakan:1600,nuki:1500};
// The scorer names yaku in Japanese; settlement shows the simplified Chinese names.
const YAKU_NAMES={'門前清自摸和':'门前清自摸和','ダブル立直':'两立直','一発':'一发','嶺上開花':'岭上开花','槍槓':'抢杠','河底撈魚':'河底捞鱼','翻牌 白':'役牌 白','翻牌 發':'役牌 发','翻牌 中':'役牌 中','一盃口':'一杯口','混全帯幺九':'混全带幺九','一気通貫':'一气通贯','三色同順':'三色同顺','三槓子':'三杠子','対々和':'对对和','混老頭':'混老头','七対子':'七对子','純全帯幺九':'纯全带幺九','二盃口':'二杯口','緑一色':'绿一色','清老頭':'清老头','国士無双':'国士无双','国士無双十三面':'国士无双十三面','四槓子':'四杠子','九蓮宝燈':'九莲宝灯','純正九蓮宝燈':'纯正九莲宝灯','四暗刻単騎':'四暗刻单骑','ドラ':'宝牌','赤ドラ':'赤宝牌','裏ドラ':'里宝牌'};
function yakuName(name){return YAKU_NAMES[name]||name.replace(/^場風/,'场风').replace(/^自風/,'自风').replace('東','东')}
function randomHex(n){const b=new Uint8Array(n);g.crypto.getRandomValues(b);return Array.from(b,x=>x.toString(16).padStart(2,'0')).join('')}
function shuffle(a){for(let i=a.length-1;i>0;i--){const b=new Uint32Array(1);let max=Math.floor(4294967296/(i+1))*(i+1);do{g.crypto.getRandomValues(b)}while(b[0]>=max);const j=b[0]%(i+1);[a[i],a[j]]=[a[j],a[i]];}return a}
function tiles(h){const a=[];for(const s of ['m','p','s','z'])for(let n=1;n<h._bingpai[s].length;n++)for(let k=0;k<h._bingpai[s][n];k++)a.push(s+(n===5&&k<h._bingpai[s][0]?0:n));return a}
function avatar(value){check(typeof value==='string'&&value.length<=12288&&(value===''||/^data:image\/jpeg;base64,\/9j\/[A-Za-z0-9+/]*={0,2}$/.test(value)),'头像格式或大小不正确');return value}
const CHARACTER_SKINS={"yiji":[400101,400102,400103,400104,400105,400106,400107],"erjietang":[400201,400202,400203,400206,400207,400208],"jianai":[400301,400302,400303,400304,400305,400306],"qianzhi":[400401,400402,400403,400404,400405,400406,400407],"xiangyuanwu":[400501,400502,400503,400504,400505,400506,400507,400508],"fuzi":[400601,400602,400603,400604,400605,400606],"bamuwei":[400701,400702,400703,400704,400705,400706,400707,400708,400709],"jiutiao":[400801,400802,400803,400804,400805,400806,400807],"zeniya":[400901,400902,400903,400904,400905,400906,400907,400908],"kawei":[401001,401002,401003,401004],"sigongxiasheng":[401101,401102,401103,401104,401105],"wangcilang":[401201,401202,401203,401204,401205],"yizhilaikong":[401301,401302,401303,401304,401305,401306],"mingzhiyingshu":[401401,401402,401403,401404,401405,401406],"qingkuniang":[401501,401502,401503],"shala":[401601,401602,401603,401604,401605,401606,401607],"erzhigonghua":[401701,401702,401706,401707,401708,401709],"baishinainai":[401801,401802,401803,401804,401805],"xiaoniaoyouchutian":[401901,401902,401903,401904,401905,401906,401907],"wushilanyangcai":[402001,402002,402003,402004,402005,402006],"lianggongxingshu":[402101,402102,402103,402104,402105,402106],"yuesefu":[402201,402202,402203],"zhaitengzhi":[402301,402302,402303,402304],"beijianshahezi":[402401,402402,402403,402404,402405,402406,402407],"aiyin":[402501,402502,402503,402504,402505],"chutao":[402601,402602,402603,402604,402605,402606],"yuejianshan":[402701,402702,402703,402704,402705],"tengbenqiluo":[402801,402802,402803,402804,402805,402806],"huiyeji":[402901,402902,402903,402904,402905,402906,402907],"ruyuelian":[403001,403002,403003,403004],"shiyuanduihai":[403101,403102,403103,403104],"ailisha":[403201,403202,403203,403204,403205,403206,403207],"siqiqiansuili":[403301,403302,403303,403304,403305],"gongyongxiao":[403401,403402,403403,403404],"yuancunhe":[403501,403502,403503,403504],"tianjiangyi":[403601,403602,403603,403604],"gongyongzhao":[403701,403702,403703,403704],"fuji":[403801,403802,403803,403804,403805,403806,403807],"qixi":[403901,403902,403903,403904,403905],"shecan":[404001,404002,404003],"zaoyinv":[404101,404102,404103],"shengzhimo":[404201,404202,404203],"taocan":[404301,404302,404303],"qihailinai":[404401,404402,404403,404404,404405],"a37":[404501,404502,404503,404504,404505],"jichuanxiang":[404601,404602,404603,404604],"laien":[404701,404702,404703,404704],"senchuanlingzi":[404801,404802,404803,404804,404805,404806],"longchuanxiayan":[404901,404902,404903,404904,404905],"akagi":[405001,405002,405003],"washizu":[405101,405102,405103],"xiyuansiyiyu":[405201,405202],"xiaoyesiqiyu":[405301,405302,405303,405304],"xiamier":[405401,405402,405403,405404,405405],"sigonghuiye":[405501,405502,405503],"baiyinyuxing":[405601,405602,405603],"zaobanai":[405701,405702,405703],"baiyingui":[405801,405802,405803],"you":[405901,405902,405903,405904,405905,405906],"zekesi":[406001,406002,406003,406004],"beiyuanlili":[406101,406102],"zhujingjiu":[406201,406202,406203],"fulumeisuizi":[406301,406302,406303],"xinzichong":[406401,406402,406403],"yuanchengsilian":[406501,406502,406503],"sigongdongshi":[406601,406602,406603,406604,406605],"qingluan":[406701,406702,406703,406704],"ruyuecaiyin":[406801,406802,406803,406804],"weilai":[406901,406902,406903,406904],"luluxiu":[407001,407002,407003],"cc":[407101,407102,407103],"zhuque":[407201,407202,407203],"kalian":[407301,407302,407303],"lanxing":[407401,407402,407403,407404],"ling":[407501,407502,407503,407504],"dongchengxuanyin":[407601,407602],"hanna":[407701,407702,407703],"musa":[407801,407802],"yiliya":[407901,407902,407903],"meiyou":[408001,408002,408003],"xiaohei":[408101,408102,408103],"jier":[408201,408202,408203],"yifu":[408301,408302,408303,408304],"jiushi":[409001,409002,409003],"linlang":[408401,408402,408403,408404],"yuanfeng":[408501,408502,408503],"shalangbaizi":[408601,408602,408603],"xiaoniaoyouxingye":[408701,408702,408703],"lubamoailu":[408801,408802,408803],"qianhuangmuyue":[408901,408902,408903],"laiya":[409301,409302,409303],"xinxiya":[409401,409402,409403],"nanfenghua":[409501,409502],"xili":[409101,409102,409103],"ju":[409201,409202,409203],"qiancangtou":[40010001,40010002,40010003],"tongkouyuanxiang":[40010101,40010102,40010103],"fuwanxiaosi":[40010201,40010202,40010203],"shichuanchucai":[40010301,40010302,40010303],"feiming":[409601,409602],"yuanxiao":[40010701,40010702,40010703],"huayubai":[409901,409902,409903],"huayuqing":[409801,409802,409803],"jiantongying":[40010801,40010802,40010803],"yuanbanlin":[40010901,40010902,40010903],"saber":[40011001,40011002,40011003],"archer":[40011101,40011102,40011103],"jian":[40010601,40010602],"sataen":[409701,409702,409703],"liyang":[40011201,40011202,40011203],"bantianyinshi":[40011301,40011302,40011303],"guixiaotailang":[40011401,40011402,40011403],"gaoshanjinzhu":[40011501,40011502,40011503],"banbenchenma":[40011601,40011602,40011603],"mila":[40011701,40011702],"beiluo":[40011801,40011802],"miya":[40011901,40011902],"jinwu":[40012001,40012002],"tongren":[40012201,40012202,40012203],"yasina":[40012301,40012302,40012303],"lifa":[40012401,40012402,40012403],"shinai":[40012501,40012502,40012503],"lingxing":[40012701,40012702],"fulilian":[40012801,40012802,40012803],"feilun":[40012901,40012902,40012903],"xiutaerke":[40013001,40013002,40013003],"youbeier":[40013101,40013102,40013103]};
const CHARACTER_EMOJIS={"yiji":[0,1,2,3,4,5,6,7,8,10,11,12,13,14,15,17,18,888,966,983,984,996,997],"erjietang":[0,1,2,3,4,5,6,7,8,10,11,12,13,14,15,17,18,888,995,998],"jianai":[0,1,2,3,4,5,6,7,8,10,11,12,13,14,15,17,18,888,959,979,999],"qianzhi":[0,1,2,3,4,5,6,7,8,10,11,12,13,14,15,17,18,888,957,986,994,999],"xiangyuanwu":[0,1,2,3,4,5,6,7,8,10,11,12,13,14,15,17,18,888,968,989,997],"fuzi":[0,1,2,3,4,5,6,7,8,10,11,12,13,14,15,17,18,888,961,977,997],"bamuwei":[0,1,2,3,4,5,6,7,8,10,11,12,13,14,15,17,18,888,961,970,976,993,999],"jiutiao":[0,1,2,3,4,5,6,7,8,10,11,12,13,14,15,17,18,888,972,991,997],"zeniya":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,966,994,998],"kawei":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,965,982],"sigongxiasheng":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,970,977,998],"wangcilang":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,959,998],"yizhilaikong":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,966,988,999],"mingzhiyingshu":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,969,982,993],"qingkuniang":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,994],"shala":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,961,970,988,996],"erzhigonghua":[0,1,2,3,4,5,6,7,8,10,11,12,14,15,17,18,888,962,982,995],"baishinainai":[0,1,2,3,4,5,6,7,8,9,10,11,12,14,15,16,17,18,888,962,994],"xiaoniaoyouchutian":[0,1,2,3,4,5,6,7,8,9,10,11,12,14,15,16,17,18,888,972,981,986],"wushilanyangcai":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,967,988,994],"lianggongxingshu":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,981,985],"yuesefu":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,991],"zhaitengzhi":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,981],"beijianshahezi":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,960,976,992],"aiyin":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,957,982],"chutao":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,973,989],"yuejianshan":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,968,988],"tengbenqiluo":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,971,991],"huiyeji":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,964,976,992],"ruyuelian":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,979],"shiyuanduihai":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,959,978],"ailisha":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,957,976,985],"siqiqiansuili":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,969],"gongyongxiao":[0,1,2,3,4,5,6,7,8,10,11,12,14,969,990],"yuancunhe":[0,1,2,3,4,5,6,7,8,10,11,12,14,969,990],"tianjiangyi":[0,1,2,3,4,5,6,7,8,10,11,12,14,969,990],"gongyongzhao":[0,1,2,3,4,5,6,7,8,10,11,12,14,969,990],"fuji":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,959,967,974],"qixi":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,961,970],"shecan":[0,1,2,3,4,5,6,7,8,10,11,12,14,987],"zaoyinv":[0,1,2,3,4,5,6,7,8,10,11,12,14,987],"shengzhimo":[0,1,2,3,4,5,6,7,8,10,11,12,14,987],"taocan":[0,1,2,3,4,5,6,7,8,10,11,12,14,987],"qihailinai":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,960,978],"a37":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,973,981],"jichuanxiang":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,967],"laien":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,957,967],"senchuanlingzi":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,965,971],"longchuanxiayan":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,964],"akagi":[0,1,2,3,4,5,6,7,8,10,11,12,14,980],"washizu":[0,1,2,3,4,5,6,7,8,10,11,12,14,980],"xiyuansiyiyu":[0,1,2,3,4,5,6,7,8,10,11,12,14,888],"xiaoyesiqiyu":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,958],"xiamier":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,974],"sigonghuiye":[0,1,2,3,4,5,6,7,8,10,11,12,14,975],"baiyinyuxing":[0,1,2,3,4,5,6,7,8,10,11,12,14,975],"zaobanai":[0,1,2,3,4,5,6,7,8,10,11,12,14,975],"baiyingui":[0,1,2,3,4,5,6,7,8,10,11,12,14,975],"you":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,960],"zekesi":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,958],"beiyuanlili":[0,1,2,3,4,5,6,7,8,10,11,12,14,888],"zhujingjiu":[0,1,2,3,4,5,6,7,8,10,11,12,14,969],"fulumeisuizi":[0,1,2,3,4,5,6,7,8,10,11,12,14,969],"xinzichong":[0,1,2,3,4,5,6,7,8,10,11,12,14,969],"yuanchengsilian":[0,1,2,3,4,5,6,7,8,10,11,12,14,969],"sigongdongshi":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,962],"qingluan":[0,1,2,3,4,5,6,7,8,10,11,12,14,888],"ruyuecaiyin":[0,1,2,3,4,5,6,7,8,10,11,12,14],"weilai":[0,1,2,3,4,5,6,7,8,10,11,12,14],"luluxiu":[0,1,2,3,4,5,6,7,8,10,11,12,14,963],"cc":[0,1,2,3,4,5,6,7,8,10,11,12,14,963],"zhuque":[0,1,2,3,4,5,6,7,8,10,11,12,14,963],"kalian":[0,1,2,3,4,5,6,7,8,10,11,12,14,963],"lanxing":[0,1,2,3,4,5,6,7,8,10,11,12,14],"ling":[0,1,2,3,4,5,6,7,8,10,11,12,14],"dongchengxuanyin":[0,1,2,3,4,5,6,7,8,10,11,12,14],"hanna":[0,1,2,3,4,5,6,7,8,10,11,12,14],"musa":[0,1,2,3,4,5,6,7,8,10,11,12,14],"yiliya":[0,1,2,3,4,5,6,7,8,10,11,12,956],"meiyou":[0,1,2,3,4,5,6,7,8,10,11,12,956],"xiaohei":[0,1,2,3,4,5,6,7,8,10,11,12,956],"jier":[0,1,2,3,4,5,6,7,8,10,11,12,956],"yifu":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,930,938],"jiushi":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,936],"linlang":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,932,951],"yuanfeng":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,935],"shalangbaizi":[0,1,2,3,4,5,6,7,8,10,12,14,952],"xiaoniaoyouxingye":[0,1,2,3,4,5,6,7,8,10,11,12,14,952],"lubamoailu":[0,1,2,3,4,5,6,7,8,10,11,12,14,952],"qianhuangmuyue":[0,1,2,3,4,5,6,7,8,10,11,12,14,952],"laiya":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,942],"xinxiya":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,941],"nanfenghua":[0,1,2,3,4,5,6,7,8,10,11,12,14,888],"xili":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,933],"ju":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,930],"qiancangtou":[0,1,2,3,4,5,6,7,8,10,11,12,14,945],"tongkouyuanxiang":[0,1,2,3,4,5,6,7,8,10,11,12,14,945],"fuwanxiaosi":[0,1,2,3,4,5,6,7,8,10,11,12,14,945],"shichuanchucai":[0,1,2,3,4,5,6,7,8,10,11,12,14,945],"feiming":[0,1,2,3,4,5,6,7,8,10,11,12,14,888],"yuanxiao":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,935],"huayubai":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,931],"huayuqing":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,931],"jiantongying":[0,1,2,3,4,5,6,7,8,10,11,12,14,940],"yuanbanlin":[0,1,2,3,4,5,6,7,8,10,11,12,14,940],"saber":[0,1,2,3,4,5,6,7,8,10,11,12,14,940],"archer":[0,1,2,3,4,5,6,7,8,10,11,12,14,940],"jian":[0,1,2,3,4,5,6,7,8,10,11,12,14,888],"sataen":[0,1,2,3,5,6,7,8,10,11,12,14,888,931],"liyang":[0,1,2,3,4,5,6,7,8,10,11,12,14,888,936],"bantianyinshi":[0,1,2,3,4,5,6,7,8,10,11,12,14,934],"guixiaotailang":[0,1,2,3,4,5,6,7,8,10,11,12,14,934],"gaoshanjinzhu":[0,1,2,3,4,5,6,7,8,10,11,12,14,934],"banbenchenma":[0,1,2,3,4,5,6,7,8,10,11,12,14,934],"mila":[0,1,2,3,4,5,6,7,8,10,11,12,888],"beiluo":[0,1,2,3,4,5,6,7,8,10,11,12,888],"miya":[0,1,2,3,4,5,6,7,8,10,11,12,888],"jinwu":[0,1,2,3,4,5,6,7,8,10,11,12,888],"tongren":[0,1,2,3,4,5,6,7,8,10,11,12,928],"yasina":[0,1,2,3,4,5,6,7,8,10,11,12,928],"lifa":[0,1,2,3,4,5,6,7,8,10,11,12,928],"shinai":[0,1,2,3,4,5,6,7,8,10,11,12,928],"lingxing":[0,1,2,3,4,5,6,7,8,10,11,12],"fulilian":[0,1,2,3,4,5,6,7,8,10,11,12,2001],"feilun":[0,1,2,3,4,5,6,7,8,10,11,12,2001],"xiutaerke":[0,1,2,3,4,5,6,7,8,10,11,12,2001],"youbeier":[0,1,2,3,4,5,6,7,8,10,11,12,2001]};
function characterChoice(c){check(c&&typeof c.character==='string'&&Object.prototype.hasOwnProperty.call(CHARACTER_SKINS,c.character)&&Number.isInteger(c.skin)&&CHARACTER_SKINS[c.character].includes(c.skin),'雀士或服饰无效');return {character:c.character,skin:c.skin}}
const WARDROBE_CATALOG={"stick":["stick-default","liqi_fish","liqi_scallion","liqi_bone","liqi_chocolate","liqi_evil","liqi_jade","liqi_red","liqi_goldbar","liqi_bianpao","liqi_jiaozi","liqi_duane","liqi_xuegao","liqi_yijitiantong","liqi_xiaoemofanbian","liqi_mofabang","liqi_jinlongyu","liqi_xhzy","liqi_hl","liqi_music","liqi_21chunjie","liqi_21cyber","liqi_21catball","liqi_21magic","liqi_21zhounian","liqi_22chunjie","liqi_22rpg","liqi_22summer","liqi_22winter","liqi_xzw22121","liqi_xzw22122","liqi_xzw22123","liqi_xzw22124","liqi_23chunjie","liqi_23rpg","liqi_23newface","liqi_23summer","liqi_23ex_fagun","liqi_23ex_gaoguai","liqi_23ex_qiubang","liqi_23ex_yuanjihua","liqi_23wansheng","liqi_24chunjie","liqi_24summer","liqi_24sanliou","liqi_24imas","liqi_24winter","liqi_25chunjie","liqi_25xila","liqi_25dongri","liqi_saki","liqi_kuangdu","liqi_akagi","liqi_kaguya","liqi_2211saki","liqi_llx","liqi_yly","liqi_24ba","liqi_25hf","liqi_25yh","liqi_26dj","liqi_25summer","liqi_26summer","liqi_26shuiyi","liqi_26wansheng","liqi_26fll"],"cloth":["cloth-chigua","cloth-default","tablecloth_green","tablecloth_lotus","tablecloth_violet","tablecloth_christmas","tablecloth_newyear","tablecloth_quehunji1","tablecloth_20chunjie","tablecloth_hl","tablecloth_dxr","tablecloth_21chunjie","tablecloth_21zhounian","tablecloth_21winter","tablecloth_22chunjie","tablecloth_22bd","tablecloth_22summer","tablecloth_22winter","tablecloth_23rml","tablecloth_23summer","tablecloth_23ex_doumiao","tablecloth_23ex_huaniao","tablecloth_23ex_yinghuochong","tablecloth_23ex_ziteng","tablecloth_23ex_anhong","tablecloth_23ex_anhui","tablecloth_23wansheng","tablecloth_23winter","tablecloth_24chunjie","tablecloth_24douyu","tablecloth_24anime","tablecloth_24haidao","tablecloth_24sanliou","tablecloth_24wansheng","tablecloth_24qilinzhan","tablecloth_24imas","tablecloth_24winter","tablecloth_25catfoodbowl","tablecloth_25mkc","tablecloth_25chunjie1","tablecloth_25chunjie2","tablecloth_25krsaishi","tablecloth_25sanyuanbei","tablecloth_25xila","tablecloth_25summer","tablecloth_25achivement1","tablecloth_25achivement2","tablecloth_25achivement3","tablecloth_25achivement4","tablecloth_26mkc","tablecloth_26chunjie1","tablecloth_26chunjie2","tablecloth_saki","tablecloth_kuangdu","tablecloth_akagi","tablecloth_kaguya","tablecloth_2211saki","tablecloth_llx","tablecloth_yly","tablecloth_24ba","tablecloth_25hf","tablecloth_25yh","tablecloth_26dj","tablecloth_official_qlz","tablecloth_official_sxz","tablecloth_official","tablecloth_26summer","tablecloth_26shuiyi","tablecloth_26wansheng","tablecloth_26gaoxiaosai","tablecloth_26fll"],"tileBack":["mjp_default","mjp_2308event","mjp_green","mjp_rosered","mjp_tianrandaiyouling","mjp_20chunjie","mjp_hl","mjp_bj","mjp_bow","mjp_21zhounian","mjp_21winter","mjp_22chunjie","mjp_22bd","mjp_22summer","mjp_22winter","mjp_23chunjie","mjp_23rml","mjp_23wenquan","mjp_23rpg","mjp_23newface","mjp_23summer","mjp_23ex_beike","mjp_23ex_juzi","mjp_23ex_xianggu","mjp_23ex_xingqiu","mjp_23ex_huise","mjp_23ex_lanse","mjp_23winter","mjp_24chunjie","mjp_24anime","mjp_24haidao","mjp_24sanliou","mjp_24wansheng","mjp_24imas","mjp_24winter","mjp_25chunjie","mjp_25xila1","mjp_25xila2","mjp_25summer","mjp_25achivement1","mjp_25achivement2","mjp_25achivement3","mjp_25achivement4","mjp_26chunjie","mjp_saki","mjp_kuangdu","mjp_akagi","mjp_kaguya","mjp_2211saki","mjp_llx","mjp_yly","mjp_24ba","mjp_25hf","mjp_25yh","mjp_26dj","mjp_official","mjp_26summer","mjp_26shuiyi","mjp_26wansheng","mjp_26gaoxiaosai","mjp_26fll"],"tileFace":["mjpface_default","mjpface_2308event","mjpface_25summer"],"headFrame":["headframe_default","headframe_catear3","headframe_douya","headframe_sxz","headframe_trailc","headframe_trailb","headframe_traila","headframe_ssz","headframe_team2109","headframe_xiyuansi","headframe_beiyuan","headframe_22winter","headframe_23chunjie","headframe_dongcheng","headframe_23summer","headframe_nanfenghua","headframe_sanliou","headframe_wansheng","headframe_25chunjie","headframe_vip","headframe_liyang","headframe_bingjing","headframe_25yh","headframe_26dj","headframe_chilin","headframe_26fll"],"lobbyBackground":["background-yard","background-autumn","beijing_zhongxia","beijing_aiai","beijing_xiaripaidui","beijing_chuyi","beijing_22summer","beijing_qifu","beijing_yinghuo","beijing_shengye","beijing_wuhui","beijing_hongguang","beijing_wuan","beijing_jiuba","beijing_fenwoshi","beijing_gufengwoshi","beijing_tangquan","beijing_dongmudaqiao","beijing_shamo","beijing_yuanlin","beijing_akagi","beijing_fengchehuatian"],"callout":["mpzs_shandian","mpzs_22event","effect_zhishi","mpzs_23winter","callout-sakura","callout-bat","callout-frost","callout-vortex","mpzs_26summer"],"riichiEffect":["riichi-fire","riichi-ice","riichi-blue","riichi-bat","riichi-afterimage","riichi-feather","effect-liqi-longteng","effect-liqi-ding","effect-liqi-23ex-maozhua","effect-liqi-23ex-liandao","effect-liqi-23ex-xueqiu","effect_liqi_saki","effect_liqi_kuangdu","effect_liqi_akagi","effect_liqi_kaguya","effect_liqi_2211saki","effect_liqi_llx","effect_liqi_yly","effect_liqi_24ba","effect_liqi_25hf","effect_liqi_25yh","effect_liqi_26dj","effect_liqi_23wansheng","effect_liqi_23winter","effect_liqi_24chunjie","effect_liqi_24haidao","effect_liqi_24summer","effect_liqi_nanfenghua","effect_liqi_24imas","effect_liqi_24winter","effect_liqi_25summer","effect_liqi_25dongri","effect_liqi_26chunjie","effect_liqi_chilin","effect_liqi_26shuiyi","effect_liqi_feichangshitai","effect_liqi_mofashaonv","effect_liqi_20chunjie","effect_liqi_szx","effect_liqi_xhzy","effect_liqi_nws","effect_liqi_jd","effect_liqi_hl","effect_liqi_music","effect_liqi_21chunjie","effect_liqi_21cyber","effect_liqi_21magic","effect_liqi_21zhounian","effect_liqi_xiyuansi","effect_liqi_21winter","effect_liqi_22chunjie","effect_liqi_22rpg","effect_liqi_beiyuan","effect_liqi_22summer","effect_liqi_23wenquan","effect_liqi_23rpg","effect_liqi_dongcheng","effect_liqi_26fll"],"winEffect":["ron-tornado","win-default","ron-flame","ron-wind","ron-sakura","ron-blackfire","ron-reactor","ron-meiguihua","ron-ko","ron-nilin","ron-youlingaoao","ron-23ex-heidong","ron-23ex-liandao","ron-23ex-shuizhu","ron-fate-hf","ron-yanhua","ron-gejumeiying","ron-mofashaonv","ron-20chunjie","ron-szx","ron-xhzy","ron-nws","ron-jd","ron-hl","ron-music","ron-21chunjie","ron-21cyber","ron-21magic","ron-21zhounian","ron-xiyuansi","ron-21winter","ron-22chunjie","ron-22rpg","ron-beiyuan","ron-22summer","ron-23wenquan","ron-23rpg","ron-dongcheng","ron-23wansheng","ron-23winter","ron-24chunjie","ron-24haidao","ron-24summer","ron-nanfenghua","ron-24imas","ron-24winter","ron-liyang","ron-25summer","ron-25dongri","ron-26chunjie","ron-saki","ron-kuangdu","ron-akagi","ron-kaguya","ron-2211saki","ron-llx","ron-yly","ron-24ba","ron-25yh","ron-26dj","ron_chilin","ron_26summer","ron_26shuiyi","ron_26fll"],"hand":["hand-human","hand-cat","hand-cat-orange","hand-dog","hand-man"],"music":["music-riichi","music-8bit","music-305026","music-305050","music-305051","music-305053","music-305054","music-305055","music-305056","music-30505001","music-30505002","music-30505003","music-30505004","music-30505005","music-30505006","music-30505007","music-306201"]};
function wardrobeSelection(value){const out={};if(value==null)return out;check(typeof value==='object'&&!Array.isArray(value),'装扮配置无效');for(const [key,ids] of Object.entries(WARDROBE_CATALOG)){const id=value[key];if(id==null||id==='')continue;check(typeof id==='string'&&ids.includes(id),'装扮资源无效');out[key]=id;}return out;}
function characterSelection(req){
 const active=req.character?characterChoice(req):{character:'yiji',skin:400101},pool=req.characterPool||[];
 check(Array.isArray(pool)&&pool.length<=1024,'随机雀士列表无效');const choices=pool.map(characterChoice),unique=[...new Map(choices.map(c=>[c.character+':'+c.skin,c])).values()];
 check(req.randomCharacters!==true||unique.length>0,'请先选择随机雀士');const profile=rankProfile(req.profile);return {...active,characterPool:unique,randomCharacters:req.randomCharacters===true,wardrobe:wardrobeSelection(req.wardrobe),...(profile?{profile}:{})};
}
// A random selection is rolled once when it is applied, so the room already shows
// the character this player will bring into the match.
function rollCharacter(p){
 if(!p.randomCharacters||!p.characterPool?.length){delete p.lobbyPick;return}
 const key=shuffle([...new Set(p.characterPool.map(c=>c.character))])[0];p.lobbyPick={...shuffle(p.characterPool.filter(c=>c.character===key).slice())[0]};
}
function pickedCharacter(p){const c=p.lobbyPick;return p.randomCharacters&&c&&(p.characterPool||[]).some(x=>x.character===c.character&&x.skin===c.skin)?c:null}
function freezeCharacter(p){
 let c={character:p.character||'yiji',skin:p.skin||400101};
 if(p.randomCharacters&&p.characterPool?.length){if(!pickedCharacter(p))rollCharacter(p);c=p.lobbyPick;}
 p.matchCharacter=c.character;p.matchSkin=c.skin;p.matchWardrobe={...(p.wardrobe||{})};
}
function publicCharacter(p,phase,prepared=false){const lobby=phase==='lobby'&&!prepared,pick=lobby&&pickedCharacter(p);return {wardrobe:{...(lobby?p.wardrobe:p.matchWardrobe||p.wardrobe||{})},character:lobby?(pick?pick.character:p.character||'yiji'):(p.matchCharacter||p.character||'yiji'),skin:lobby?(pick?pick.skin:p.skin||400101):(p.matchSkin||p.skin||400101)}}
// Each device keeps its own ranked record; rooms only relay the published level
// (0-14: 初心1..雀圣3, 15+: 魂天 Lv) and the equipped title for display.
function rankProfile(v){const level=x=>Number.isInteger(x)&&x>=0&&x<=64?x:0;return v&&typeof v==='object'&&v.set!==false?{set:true,rank4:level(v.rank4),rank3:level(v.rank3),title:String(v.title||'').slice(0,32),...(/^(traveler|queshi|quejie|quehao|quesheng|hunTian|firstYakuman|hundred|[0-9]{6})$/.test(v.titleId||'')?{titleId:v.titleId}:{})}:undefined}
const CARD_LIMIT=6*1024, RECENT_LIMIT=120;
const CARD_MODES=['ranked','friend','competition'];
const CARD_TOTALS=['matches','hands','wins','tsumo','dealIns','riichi','calls','winTurns','winPoints','ura'];
const CARD_HIGHLIGHTS=['yakuman','kazoe','sanbaiman','baiman','nagashi','doubleRiichi'];
const CARD_LIMIT_NAMES=['满贯','跳满','倍满','三倍满','累计役满','役满','2倍役满','3倍役满','4倍役满','5倍役满','6倍役满'];
const cardInt=(v,max=1000000000)=>Number.isInteger(v)&&v>=0?Math.min(v,max):0;
const cardFields=(v,keys)=>Object.fromEntries(keys.filter(k=>Number.isInteger(v?.[k])&&v[k]>0).map(k=>[k,cardInt(v[k])]));
const cardTile=v=>typeof v==='string'&&/^(?:[mps][0-9]|z[1-7])$/.test(v);
const cardMeld=v=>typeof v==='string'&&v.length<=6&&M.Shoupai.valid_mianzi(v)===v;
function cleanCardMode(m){
 const b=m.best, totals=cardFields(m.totals,CARD_TOTALS);
 totals.places=Array.from({length:4},(_,i)=>cardInt(m.totals?.places?.[i]));
 const best=b&&cardTile(b.tile)&&Array.isArray(b.tiles)&&b.tiles.length<=14&&b.tiles.every(cardTile)&&
  Array.isArray(b.melds)&&b.melds.length<=4&&b.melds.every(cardMeld)?
  {tile:b.tile,tiles:b.tiles,melds:b.melds,ron:b.ron===true,limit:CARD_LIMIT_NAMES.includes(b.limit)?b.limit:'',
   fanshu:cardInt(b.fanshu,128),fu:cardInt(b.fu,200),damanguan:cardInt(b.damanguan,16),defen:cardInt(b.defen)}:undefined;
 const places=Array.isArray(m.places)?m.places.slice(-50).filter(x=>Number.isInteger(x)&&x>=1&&x<=m.n):[];
 return {category:m.category,n:m.n,totals,highlights:cardFields(m.highlights,CARD_HIGHLIGHTS),places,...(best?{best}:{})};
}
function updatePublicCard(p,v){
 if(v?.schema!==1||typeof v.playerId!=='string'||!(/^[1-9][0-9]{8}$/).test(v.playerId))return;
 // A joined seat keeps the identity it advertised. A replacement gets a fresh token and card.
 if(p.publicCard&&p.publicCard.playerId!==v.playerId)return;
 const rank=r=>({level:cardInt(r?.level,64),points:cardInt(r?.points,1000000)});
 const rank4=rank(v.rank4),rank3=rank(v.rank3);
 const titleId=(typeof v.titleId==='string'&&rankProfile({titleId:v.titleId}).titleId)||'traveler';
 const base={schema:1,playerId:v.playerId,titleId,rank4,rank3,peak4:Math.max(rank4.level,cardInt(v.peak4,64)),peak3:Math.max(rank3.level,cardInt(v.peak3,64))};
 const medals=v.achievements;
 if(medals&&['gold','silver','bronze'].every(k=>Number.isInteger(medals[k])&&medals[k]>=0))
  base.achievements={gold:cardInt(medals.gold,999),silver:cardInt(medals.silver,999),bronze:cardInt(medals.bronze,999)};
 const modes=[];
 if(Array.isArray(v.modes))for(const m of v.modes.slice(0,6)){
  if(m&&CARD_MODES.includes(m.category)&&(m.n===3||m.n===4)&&!modes.some(x=>x.category===m.category&&x.n===m.n))modes.push(cleanCardMode(m));
 }
 const card={...base,modes};
 // Reserve space for the authoritative seat name, character, skin and frame.
 const bytes=encodeURIComponent(JSON.stringify(card)).replace(/%[0-9A-F]{2}/g,'x').length;
 p.publicCard=bytes<=CARD_LIMIT-256?card:base;
}
function seatCard(p){
 const {character,skin,wardrobe}=publicCharacter(p,'play');
 const headFrame=WARDROBE_CATALOG.headFrame.includes(wardrobe.headFrame)?wardrobe.headFrame:'';
 return {...p.publicCard,name:p.name,character,skin,headFrame};
}
const SPECTATE_DELAYS=[0,120,300,-1], OBSERVER_LIMIT=8, OBSERVER_IDLE=30000;
const HISTORY_MS=330000, HISTORY_FRAMES=2048, HISTORY_BYTES=8*1024*1024;
const observerClock=()=>g.performance.now();
const observerEncoder=typeof g.TextEncoder==='function'?new g.TextEncoder():null;
const utf8Length=value=>observerEncoder?observerEncoder.encode(value).length:encodeURIComponent(value).replace(/%[0-9A-F]{2}/g,'x').length;
const spectateSetting=s=>s.spectate??0;
function failure(code,error,extra={}){return {ok:false,code,error,...extra};}
function listingSeat(p,seat,s){
 const {character,skin}=publicCharacter(p,s.phase,!!s.resourceSetup);
 const ai=s.aiLevel===1?2:5;
 return {seat,name:p.name,bot:!!p.bot,character,skin,titleId:p.profile?.titleId||p.publicCard?.titleId||'traveler',
  rank3:p.bot?ai:p.profile?.rank3??p.publicCard?.rank3?.level??0,rank4:p.bot?ai:p.profile?.rank4??p.publicCard?.rank4?.level??0};
}
function tableCard(p){
 if(p.bot)return null;
 const rank=level=>({level,points:0});
 return p.publicCard?seatCard(p):{...seatCard(p),schema:1,titleId:p.profile?.titleId||'traveler',
  rank3:rank(p.profile?.rank3||0),rank4:rank(p.profile?.rank4||0),peak3:p.profile?.rank3||0,peak4:p.profile?.rank4||0};
}
function publicResult(result){
 if(!result)return null;
 const {title,delta,matchOver,repeat,details,draw,abort,abortHand,drawDetails,rules,standings}=result;
 return {title,delta,matchOver,repeat,details,draw,abort,abortHand,drawDetails,rules,
  standings:standings?.map(({seat,place,score,bot})=>({seat,place,score,bot}))};
}

function paipuSeat(p,s){
 const {rank3,rank4,titleId}=listingSeat(p,0,s);
 const rank=level=>({level,stars:level<15?level%3+1:0});
 return {...publicCharacter(p,'play'),name:p.name,avatar:p.avatar||'',bot:!!p.bot,
  ...paipuControl(p),titleId,title:p.profile?.title||'',rank3:rank(rank3),rank4:rank(rank4),hasProfile:!p.bot&&!!p.profile};
}
function paipuControl(p){
 return {auto:!!p.auto,autoReason:p.autoReason||'',takeoverMask:!!p.departed||!!p.auto&&['offline','timeout'].includes(p.autoReason)};
}
function paipuResult(r){
 const {title,delta,matchOver,repeat,draw,abort,abortHand,drawDetails,nagashi}=r;
 const details=r.details.map(({seat,from,winSource,tiles,tile,melds,nuki,ura,yaku,limit,score})=>{
  const {fu,fanshu,damanguan,defen,delta}=score;
  return {seat,from,winSource,tiles,tile,melds,nuki,ura,yaku,limit,score:{fu:fu||0,fanshu:fanshu||0,damanguan:damanguan||0,defen,delta}};
 });
 return {title,delta,matchOver,repeat,draw,abort,abortHand,drawDetails,details,...(nagashi?.length?{nagashi}:{})};
}

class ObserverHistory{
 constructor(){
  this.frames=new Array(HISTORY_FRAMES);this.head=0;this.length=0;this.bytes=0;
  this.cards=new Map();this.bySeq=new Map();this.seq=0;
 }
 at(i){return this.frames[(this.head+i)%HISTORY_FRAMES];}
 remove(i){
  const slot=(this.head+i)%HISTORY_FRAMES,frame=this.frames[slot];
  this.frames[slot]=undefined;this.length--;if(i===0)this.head=(this.head+1)%HISTORY_FRAMES;
  this.bySeq.delete(frame.seq);this.bytes-=frame.bytes;
  for(const card of frame.cards)if(card&&!--card.refs){this.cards.delete(card.json);this.bytes-=card.bytes;}
 }
 expire(now){
  // Keep the predecessor of the retention window, even on an idle table.
  while(this.length>1&&this.at(1).t<=now-HISTORY_MS)this.remove(0);
 }
 add(stamp,table,hands,cards,wasViewed){
  const json=JSON.stringify({table,hands});
  const frame={...stamp,seq:++this.seq,json,bytes:utf8Length(json),waits:[]};
  const last=this.at(this.length-1);
  if(last&&!stamp.edge&&!last.edge&&last.matchSeq===stamp.matchSeq&&
     Math.floor(last.t/250)===Math.floor(stamp.t/250)&&!wasViewed(last.seq))this.remove(this.length-1);
  if(this.length===HISTORY_FRAMES)this.remove(0);
  frame.cards=cards.map(card=>{
   if(!card)return null;
   const json=JSON.stringify(card);
   let entry=this.cards.get(json);
   if(!entry){entry={json,refs:0,bytes:utf8Length(json)};this.cards.set(json,entry);this.bytes+=entry.bytes;}
   entry.refs++;return entry;
  });
  this.frames[(this.head+this.length++)%HISTORY_FRAMES]=frame;
  this.bySeq.set(frame.seq,frame);this.bytes+=frame.bytes;
  this.expire(stamp.t);
  while(this.length&&this.bytes>HISTORY_BYTES)this.remove(0);
 }
 select(matchSeq,cutoff){
  let lo=0,hi=this.length;
  while(lo<hi){const mid=(lo+hi)>>>1;if(this.at(mid).t<=cutoff)lo=mid+1;else hi=mid;}
  for(let i=lo-1;i>=0;i--){const frame=this.at(i);if(frame.matchSeq===matchSeq)return frame;if(frame.matchSeq<matchSeq)break;}
  return null;
 }
 first(matchSeq){
  for(let i=0;i<this.length;i++){const frame=this.at(i);if(frame.matchSeq===matchSeq)return frame;}
  return null;
 }
}
function emptyStats(){return {hands:0,wins:0,tsumo:0,dealIns:0,riichi:0,calls:0,winTurns:0,winPoints:0,ura:0,best:null,titleFacts:[],highlights:{yakuman:0,kazoe:0,sanbaiman:0,baiman:0,nagashi:0,doubleRiichi:0}}}
function bestKey(d){return [d.damanguan||0,d.fanshu||0,d.fu||0,d.defen||0]}
function better(a,b){const x=bestKey(a),y=bestKey(b);for(let i=0;i<x.length;i++)if(x[i]!==y[i])return x[i]>y[i];return false}
function player(name,token){return {name,avatar:"",token:token||randomHex(18),recovery:randomHex(6),score:0,hand:'',river:[],riichi:0,riichiOrder:0,ippatsu:false,nuki:0,temp:false,permanent:false,kans:0,ready:false,requests:[]}}
class Room{
 constructor(host,save,snapshot,observerNow=observerClock){this.host=host;this.save=save||(()=>{});this.s=snapshot?JSON.parse(snapshot):null;if(this.s&&![1,2].includes(this.s.aiLevel))this.s.aiLevel=2;this.seen={};this._bootAt=Date.now();this._waiting={};this._aiNow=()=>Date.now();this._aiPlan=null;if(this.s?.resourceSetup){this.s.resourceSetup.revision=++this.s.resourceRevision;this.s.resourceSetup.confirmations={};}
  this.observerNow=observerNow;this.observers=new Map();this.history=new ObserverHistory();
  if(this.s){
   const s=this.s;s.audioRoom||=randomHex(8);s.createdAt||=s.matchStartedAt||this._bootAt;
   // An already terminal pre-upgrade snapshot has no archived entry to retain on rematch.
   if(s.result?.matchOver&&s.matchSeq>0&&!s.paipuArchive?.some(entry=>entry.matchSeq===s.matchSeq))this.sealPaipu(s.result);
  }
  this.captureObserverFrame();
 }
 listing(){
  const s=this.s;
  if(!s||s.phase!=='lobby'&&(spectateSetting(s)===-1||s.result?.matchOver))return null;
  return {roomId:s.audioRoom,pin:s.pin,n:s.n,rounds:s.rounds,category:s.lobbyCategory||'friend',
   phase:s.phase==='lobby'?'lobby':'playing',matchSeq:s.matchSeq||0,createdAt:s.createdAt,startedAt:s.matchStartedAt||0,
   spectate:spectateSetting(s),players:s.players.map((p,i)=>listingSeat(p,i,s))};
 }
 listingJson(){
  // The native discovery bridge only needs a fresh projection after a version change.
  const s=this.s,key=s?s.audioRoom+':'+s.version:'';
  if(this.listingCache?.key!==key)this.listingCache={key,json:JSON.stringify(this.listing())};
  return this.listingCache.json;
 }
 captureObserverFrame(){
  const s=this.s;
  if(!s){
   if(this.history.length||this.observers.size){this.history=new ObserverHistory();this.observers.clear();}
   return;
  }
  if(s.phase==='lobby'||spectateSetting(s)===-1)return;
  const t=this.observerNow(), matchSeq=s.matchSeq||0, handSeq=s.handSeq||0;
  this.history.expire(t);
  const latest=this.history.at(this.history.length-1), terminal=!!s.result?.matchOver;
  const version=s.version, emoteSeq=s.emoteSeq||0;
  if(latest&&latest.version===version&&latest.matchSeq===matchSeq&&latest.handSeq===handSeq&&
     latest.emoteSeq===emoteSeq&&latest.phase===s.phase&&latest.terminal===terminal&&latest.audioSeq===(s.audioSeq||0))return;
  const hands=s.players.map(p=>({hand:p.hand,dealt:p.dealt,temp:p.temp,permanent:p.permanent,kans:p.kans}));
  const players=s.players.map((p,i)=>{
   const h=this.h(i);
   return {...publicCharacter(p,s.phase),name:p.name,profile:p.bot?null:p.profile,bot:!!p.bot,
    aiLevel:p.bot?s.aiLevel:0,score:p.score,wind:this.wind(i),riichi:p.riichi,riichiOrder:p.riichiOrder||0,
    nuki:p.nuki,river:p.river,melds:h._fulou,count:tiles(h).length};
  });
  const table={spectator:true,roomId:s.audioRoom,audioRoom:s.audioRoom,phase:s.phase,version,n:s.n,
   round:s.round,rounds:s.rounds,dealer:s.dealer,honba:s.honba,sticks:s.sticks,turn:s.turn,
   lobby:{category:s.lobbyCategory||'friend',red:s.red!==false,managed:!!s.lobbyFlow},
   spectate:spectateSetting(s),remaining:this.remain(),indicators:s.indicators.slice(0,1+this.totalKans()),
   players,handSeq,dealtAt:s.dealtAt||0,matchSeq,matchStartedAt:s.matchStartedAt||0,last:s.last,log:s.log,
   audioSeq:s.audioSeq||0,audioEvents:s.audioEvents||[],emoteSeq,
   emotes:(s.emotes||[]).filter(e=>Date.now()-e.at<5000).map(e=>({...e,ageMs:Math.max(0,Date.now()-e.at)})),
   result:publicResult(s.result),pending:s.pending?{from:s.pending.from,tile:s.pending.tile,kind:s.pending.kind,riichi:!!s.pending.riichi}:null};
  const edge=!latest||latest.matchSeq!==matchSeq||latest.handSeq!==handSeq||!latest.terminal&&terminal;
  this.history.add({t,matchSeq,handSeq,version,emoteSeq,edge,terminal,phase:s.phase,audioSeq:table.audioSeq},
   table,hands,s.players.map(tableCard),seq=>Array.from(this.observers.values()).some(observer=>observer.seq===seq));
 }
 expireObservers(now){
  for(const [token,observer] of this.observers)if(now-observer.last>=OBSERVER_IDLE)this.observers.delete(token);
 }
 observerFrame(matchSeq,delay,now){
  this.history.expire(now);
  const frame=this.history.select(matchSeq,now-delay);
  if(frame)return {frame};
  const first=this.history.first(matchSeq);
  if(!first&&matchSeq!==(this.s.matchSeq||0))return {reply:failure('SPECTATE_ENDED','观战对局已结束')};
  return {reply:failure('SPECTATE_WAIT','尚未到观战时间',{retryAfterMs:Math.max(1,Math.ceil((first?.t??now)+delay-now))})};
 }
 spectatorView(frame,seat,wantWaits){
  const {table,hands}=JSON.parse(frame.json);
  const h=M.Shoupai.fromString(hands[seat].hand);
  let hint={waits:[],waitDetails:[],furiten:false,yakumanIndicator:0};
  if(wantWaits&&['play','reaction'].includes(table.phase)){
   if(!frame.waits[seat]){
    // Reuse the player calculation on the historical state with no live inputs.
    const past=Object.create(Room.prototype);
    past.s={...table,wall:new Array(table.remaining),players:table.players.map((p,i)=>({...p,...hands[i]}))};
    frame.waits[seat]={...past.hints(seat,h,[]),waits:past.waits(h)};
    // Cache only when there is room within the encoded history budget.
    const bytes=utf8Length(JSON.stringify(frame.waits[seat]));
    if(this.history.bytes+bytes<=HISTORY_BYTES){frame.bytes+=bytes;this.history.bytes+=bytes;}
    else {hint=frame.waits[seat];delete frame.waits[seat];}
   }
   hint=frame.waits[seat]||hint;
  }
  return {...table,...hint,you:seat,hand:tiles(h),drawn:h._zimo?.length===2?h._zimo:null,openingHand:hands[seat].dealt,
   options:[],discardHints:[]};
 }
 observerState(req,observer,now){
  const seat=req.seat??0,wantWaits=req.wantWaits===true;
  if(!Number.isInteger(seat)||seat<0||seat>=this.s.n)return failure('SPECTATE_SEAT','无效的观战视角');
  const {frame,reply}=this.observerFrame(observer.matchSeq,observer.delay,now);
  if(reply)return reply;
  if(frame.seq===req.sinceSeq&&observer.seq===frame.seq&&observer.seat===seat&&observer.wantWaits===wantWaits)
   return {ok:true,unchanged:true,seq:frame.seq};
  const state=this.spectatorView(frame,seat,wantWaits);
  Object.assign(observer,{seq:frame.seq,seat,wantWaits});
  return {ok:true,state,seq:frame.seq};
 }
 observerRequest(req){
  const s=this.s,now=this.observerNow();
  this.expireObservers(now);
  if(req.op==='spectatorLeave'){this.observers.delete(req.spectatorToken);return {ok:true};}
  if(req.op==='spectate'){
   if(!s||req.roomId!==s.audioRoom||String(req.pin)!==s.pin)return failure('ROOM_CHANGED','房间已关闭或变更');
   if(spectateSetting(s)===-1)return failure('SPECTATE_DISABLED','房间禁止观战');
   if(s.phase==='lobby'||s.result?.matchOver||req.matchSeq!==(s.matchSeq||0))return failure('SPECTATE_ENDED','观战对局已变更');
   const observer={roomId:s.audioRoom,matchSeq:s.matchSeq||0,delay:spectateSetting(s)*1000,last:now};
   const {reply}=this.observerFrame(observer.matchSeq,observer.delay,now);
   if(reply)return reply;
   if(this.observers.size>=OBSERVER_LIMIT)return failure('SPECTATE_FULL','观战人数已满');
   const response=this.observerState(req,observer,now);
   if(!response.ok)return response;
   const spectatorToken='ob_'+randomHex(18);this.observers.set(spectatorToken,observer);
   return {...response,spectatorToken};
  }
  const observer=this.observers.get(req.spectatorToken);
  if(!s||!observer||observer.roomId!==s.audioRoom)return failure('SPECTATE_SESSION','观战会话已失效');
  if(req.op==='spectatorState'){observer.last=now;return this.observerState(req,observer,now);}
  const frame=this.history.bySeq.get(req.seq);
  if(!frame||req.seq!==observer.seq||frame.matchSeq!==observer.matchSeq)return failure('CARD_FRAME','观战画面已更新');
  const card=Number.isInteger(req.seat)&&frame.cards[req.seat];
  return card?{ok:true,publicCard:JSON.parse(card.json)}:failure('CARD_UNAVAILABLE','该座位没有玩家资料');
 }
 controlled(p){return !!(p.bot||p.auto)}
 rememberTable(){
  const s=this.s, history=s.recentTable;
  // A pre-upgrade snapshot can begin tracking at its next dealt hand.
  const table=history?.seq===s.matchSeq?history:s.recentTable={seq:s.matchSeq,players:{}};
  const humans=s.players.filter(p=>!p.bot&&p.publicCard);
  for(const p of humans){
   const entry=table.players[p.token]??={peers:[]};
   entry.card=seatCard(p);
   for(const other of humans){
    if(other.publicCard.playerId===p.publicCard.playerId)continue;
    entry.peers=entry.peers.filter(token=>token!==other.token);
    entry.peers.push(other.token);
    if(entry.peers.length>RECENT_LIMIT)entry.peers.shift();
   }
  }
  const retained=new Set(humans.map(p=>p.token));
  for(const p of humans)for(const token of table.players[p.token].peers)retained.add(token);
  for(const token of Object.keys(table.players))if(!retained.has(token))delete table.players[token];
 }
 refreshTableCard(p){
  const table=this.s.recentTable, entry=table?.players[p.token];
  if(entry&&p.publicCard)entry.card=seatCard(p);
 }
 resultFor(p){
  const s=this.s,r=s.result,table=s.recentTable,entry=table?.players[p.token];
  if(!r?.matchOver||!p.publicCard||!entry||table.seq!==s.matchSeq||p.recentAck===s.matchSeq)return r;
  const cards=new Map();
  for(const token of entry.peers){
   const card=table.players[token]?.card;
   if(card&&card.playerId!==p.publicCard.playerId){
    cards.delete(card.playerId);
    cards.set(card.playerId,card);
   }
  }
  return cards.size?{...r,recentOpponents:[...cards.values()].reverse(),recentOpponentsAt:s.resultFinishedAt}:r;
 }
 acknowledgeRecent(p,key){
  const s=this.s;
  if(s.result?.matchOver&&p.publicCard&&p.recentAck!==s.matchSeq&&key===(s.audioRoom||s.pin)+':'+s.matchSeq){
   p.recentAck=s.matchSeq;
   this.save(JSON.stringify(s));
   return true;
  }
  return false;
 }
 resourcesReady(){const s=this.s;if(!s?.resourceSetup)return false;return s.players.every(p=>p.bot||p.resourceProtocol!==1||['ready','fallback'].includes(s.resourceSetup.confirmations[p.token]?.state));}
 resourceView(){const s=this.s;if(!s?.resourceSetup)return null;const x=s.resourceSetup;return {revision:x.revision,createdAt:x.createdAt,ready:this.resourcesReady(),choices:x.choices,wardrobes:x.wardrobes||s.players.map(p=>({...p.matchWardrobe||p.wardrobe||{}})),players:s.players.map((p,seat)=>({seat,state:p.bot||p.resourceProtocol!==1?'ready':x.confirmations[p.token]?.state||'pending',progress:p.bot||p.resourceProtocol!==1||['ready','fallback'].includes(x.confirmations[p.token]?.state)?100:x.confirmations[p.token]?.progress||0,fallbackCharacters:x.confirmations[p.token]?.fallback||[],fallbackWardrobes:x.confirmations[p.token]?.fallbackWardrobes||[]}))};}

 presence(now,beforeChange=()=>{}){
  const s=this.s;let changed=false;if(s.phase==='lobby'&&s.resourceSetup&&now-(s.resourceSetup.updatedAt||s.resourceSetup.createdAt)>180000){delete s.resourceSetup;changed=true;}
  for(let i=0;i<s.players.length;i++){
   const p=s.players[i];if(p.bot)continue;
   const lastSeen=this.seen[p.token]||this._bootAt,unavailable=p.away||now-lastSeen>=12000;
   if(unavailable){
    // Presence detection is immediate; AI control has its own full grace period.
    // Polls and repeated background notifications must not restart that clock.
    if(p.away&&!Number.isFinite(p.awaySince)){beforeChange();p.awaySince=now;changed=true;}
    const absentSince=p.away?p.awaySince:lastSeen;
    if(now-absentSince>=120000&&(!p.auto||p.autoReason!=='offline')){beforeChange();p.auto=true;p.autoReason='offline';this.paipuSeatChange(i);changed=true;}
    continue;
   }
   const activeSince=Math.max(p.lastInputAt||s.matchStartedAt||this._bootAt,s.matchOpeningUntil||0);
   if(!p.auto&&s.idleSeconds!==0&&now-activeSince>=120000){beforeChange();p.auto=true;p.autoReason='timeout';this.paipuSeatChange(i);changed=true;}
  }
  return changed;
 }
 advanceResult(){
  const s=this.s;
  if(s.result.matchOver){s.matchSeq=(s.matchSeq||0)+1;s.matchStartedAt=Date.now();s.matchOpeningUntil=s.matchStartedAt+6000;s.round=0;s.dealer=s.initialDealer;s.honba=0;s.sticks=0;s.players.forEach(p=>p.score=s.n===3?35000:25000);s.matchStats=s.players.map(emptyStats);this.beginPaipu();}
  else {s.honba=s.result.draw||s.result.repeat?s.honba+1:0;if(!s.result.repeat){s.dealer=(s.dealer+1)%s.n;s.round++;}}
  this.newHand();
 }
 advanceIfReady(beforeChange=()=>{},attended=false){
  const s=this.s;if(s?.phase!=='result')return false;
  if(!Number.isFinite(s.resultFinishedAt))s.resultFinishedAt=Date.now();
  // Let an unattended AI match finish, then retain its terminal result.
  // A player's own tap on the result screen is attended and may continue it.
  if(s.result.matchOver&&!attended&&(s.result.autoTerminal||s.players.every(p=>this.controlled(p)))){s.result.autoTerminal=true;return false;}
  const now=Date.now(),online=p=>!p.bot&&!p.away&&now-(this.seen[p.token]||0)<12000;
  // Online viewers, including auto-play seats, acknowledge only after their
  // local win/draw and score presentation. Offline seats cannot block them.
  if(!s.players.some(online)){
   if(!s.players.every(p=>this.controlled(p))||now-(s.resultFinishedAt||now)<12000)return false;
  }else if(!s.players.every(p=>p.bot||p.ready||this.controlled(p)&&!online(p)))return false;
  beforeChange();this.advanceResult();return true;
 }
 sound(kind,seat,tile,riichi,nuki,win,meld){const s=this.s;s.audioSeq=(s.audioSeq||0)+1;s.audioEvents=(s.audioEvents||[]).concat({id:s.audioSeq,kind,seat,tile:tile||null,riichi:!!riichi,...(kind==='discard'?{riverIndex:s.players[seat].river.length}:{}),...(nuki?{nuki}:{}),...(win?{from:win.from,winSource:win.kind}:{}),...(meld?{meld:meld.value,meldKind:meld.kind,meldIndex:meld.index,from:meld.from}:{}),at:Date.now()}).slice(-24);}
 beginPaipu(){
  const s=this.s;
  const rules={n:s.n,rounds:s.rounds,category:s.lobbyCategory||'friend',start:s.n===3?35000:25000,
   initialDealer:s.initialDealer,red:s.red!==false,aiLevel:s.aiLevel||2};
  s.paipuActive={v:1,roomId:s.audioRoom,matchSeq:s.matchSeq,startedAt:s.matchStartedAt,rules,
   seats:s.players.map(p=>paipuSeat(p,s)),replacements:[],hands:[]};
  s.paipuIdentity=s.players.map((_,i)=>i);
 }
 paipuEvent(kind,...args){
  const s=this.s,hands=s.paipuActive?.hands,hand=hands?.[hands.length-1];
  if(!hand)return;
  const capture=s.paipuCapture,changes=[];
  for(let i=0;i<s.n;i++){
   const h=this.h(i),waiting=this.waits(h);
   const base=h._zimo?.length===2?h.clone().dapai(h._zimo+'_'):h;
   const info=s.phase==='result'?{waits:[],furiten:false}:this.waitInfo(i,base);
   const detail=info.waits.map(w=>[w.tile,w.remaining,(w.ron?1:0)|(w.tsumo?2:0),w.ronHan,w.tsumoHan,w.yakumanRon,w.yakumanTsumo]);
   // "waits" is the live hand's wait set; "waitDetails" also includes the pre-draw shape.
   const value=[+info.furiten,detail,s.phase==='result'?waiting:waiting.length>0];
   const key=JSON.stringify(value);
   if(capture.waits[i]!==key){changes.push([i,...value]);capture.waits[i]=key;}
  }
  const sounds=s.audioEvents.filter(e=>e.id>capture.audioSeq).map(e=>e.at);
  capture.audioSeq=s.audioSeq;
  hand.events.push([kind,args,changes,sounds,s.version]);
 }
 paipuHand(wall){
  const s=this.s;if(!s.paipuActive)return;
  s.paipuActive.hands.push({handSeq:s.handSeq,round:s.round,dealer:s.dealer,honba:s.honba,sticks:s.sticks,
   scores:s.players.map(p=>p.score),dealtAt:s.dealtAt,layout:1,wall:wall.join(''),salt:randomHex(16),audioStart:s.audioSeq||0,events:[]});
  s.paipuCapture={waits:[],audioSeq:s.audioSeq||0};
 }
 paipuSeatChange(i,replaced=false){
  const s=this.s,p=s.players[i],record=s.paipuActive;
  if(!record)return;
  if(!replaced){this.paipuEvent('s',i,paipuControl(p));return;}
  const index=s.n+record.replacements.length;
  record.replacements.push(paipuSeat(p,s));
  s.paipuIdentity[i]=index;
  this.paipuEvent('s',i,index);
 }
 sealPaipu(result){
  const s=this.s,record=s.paipuActive;
  if(record){
   record.hands[record.hands.length-1].result=paipuResult(result);
   this.paipuEvent('f',s.sticks);
  }
  if(!result.matchOver)return;
  const seats=s.players.map(p=>!p.bot&&!p.departed?p.token:null);
  if(record){
   record.endedAt=s.resultFinishedAt;
   record.standings=result.standings.map(({seat,place,score,stats})=>({seat,place,score,identity:s.paipuIdentity[seat],
    riichi:stats?.riichi||0,wins:stats?.wins||0,tsumo:stats?.tsumo||0,dealIns:stats?.dealIns||0,highest:stats?.best?.limit||''}));
  }
  s.paipuArchive=(s.paipuArchive||[]).concat({matchSeq:s.matchSeq,seats,record:record||null}).slice(-2);
  delete s.paipuActive;delete s.paipuCapture;delete s.paipuIdentity;
 }
 paipuRequest(req){
  const s=this.s;
  if(req.spectatorToken||typeof req.token!=='string'||req.token.startsWith('ob_'))
   return failure('PAIPU_DENIED','仅终局在座的玩家可领取牌谱');
  if(!s||req.roomId!==s.audioRoom)return failure('PAIPU_GONE','牌谱所在房间已关闭或变更');
  const seat=s.players.findIndex(p=>!p.bot&&!p.departed&&p.token===req.token);
  const entry=s.paipuArchive?.find(p=>p.matchSeq===req.matchSeq);
  if(seat<0||entry&&entry.seats[seat]!==req.token)return failure('PAIPU_DENIED','仅终局在座的玩家可领取牌谱');
  if(entry?.record)return {ok:true,ownSeat:seat,paipuJson:JSON.stringify(entry.record)};
  if(entry||req.matchSeq===s.matchSeq&&s.result?.matchOver)return failure('PAIPU_UNAVAILABLE','该场对局没有完整牌谱');
  return failure('PAIPU_GONE','该场牌谱尚未封存或已过期');
 }
 configureBots(req){
  const enabled=req.randomBotAppearance===true,pool=req.botCharacters||[];check(Array.isArray(pool)&&pool.length<=Object.keys(CHARACTER_SKINS).length,'电脑形象列表无效');
  const choices=pool.map(characterChoice);check(!enabled||choices.length>0,'没有可用的电脑形象');
  this.s.randomBotAppearance=enabled;this.s.botCharacters=[...new Map(choices.map(c=>[c.character,c])).values()];
  // Optional AI outfits: the host's downloaded ids per seat-specific category.
  // Unknown categories or ids are dropped; the room's resource preparation then
  // fetches them for every other player like any human's outfit.
  const offered=req.botWardrobes||[];check(Array.isArray(offered)&&offered.length<=BOT_WARDROBE.length*2,'电脑装扮列表无效');const pools={};
  if(req.randomBotWardrobe===true)for(const e of offered){if(!e||!BOT_WARDROBE.includes(e.category)||!Array.isArray(e.ids))continue;const ids=[...new Set(e.ids.filter(id=>typeof id==='string'&&WARDROBE_CATALOG[e.category].includes(id)))];if(ids.length)pools[e.category]=ids;}
  this.s.randomBotWardrobe=req.randomBotWardrobe===true&&Object.keys(pools).length>0;this.s.botWardrobes=pools;
 }
 addBot(){const s=this.s;check(s.players.length<s.n,'座位已满');let n=1;while(s.players.some(p=>p.name==='AI · '+n))n++;const p=player('AI · '+n);p.bot=true;
  let choice={character:'yiji',skin:400101};if(s.randomBotAppearance&&s.botCharacters?.length){const used=new Set(s.players.filter(p=>p.bot).map(p=>p.character)),fresh=s.botCharacters.filter(c=>!used.has(c.character));choice=shuffle((fresh.length?fresh:s.botCharacters).slice())[0];}Object.assign(p,choice);
  p.wardrobe={};if(s.randomBotWardrobe)for(const [category,ids] of Object.entries(s.botWardrobes||{}))p.wardrobe[category]=shuffle(ids.slice())[0];
  s.players.push(p);}
 emote(i,req){
  const s=this.s,p=s.players[i],now=Date.now();check(['play','reaction'].includes(s.phase),'当前不能发送表情');
  const identity=publicCharacter(p,s.phase),allowed=CHARACTER_EMOJIS[identity.character]||[];
  check(Number.isInteger(req.emoji)&&allowed.includes(req.emoji),'该角色没有这个表情');check(!Number.isFinite(p.lastEmoteAt)||now-p.lastEmoteAt>=5000,'表情冷却中');
  p.lastEmoteAt=now;s.emoteSeq=(s.emoteSeq||0)+1;s.emotes=(s.emotes||[]).filter(e=>now-e.at<5000).concat({id:s.emoteSeq,seat:i,emoji:req.emoji,...identity,at:now}).slice(-16);
  if(!p.bot){
   // Reference Desktop.showAIEmo: each AI responds with probability 0.3.
   // Keep the requested 1200-1700ms delay and schedule once on the room host.
   const pending=s.botEmoteReplies||(s.botEmoteReplies=[]);
   s.players.forEach((bot,seat)=>{
    if(!bot.bot||pending.some(e=>e.seat===seat)||Math.random()>=.3)return;
    const dueAt=now+1200+Math.floor(Math.random()*501),appearance=publicCharacter(bot,s.phase);
    if(Number.isFinite(bot.lastEmoteAt)&&dueAt-bot.lastEmoteAt<5000)return;
    const allowed=(CHARACTER_EMOJIS[appearance.character]||[]).filter(id=>id>=0&&id<9);if(!allowed.length)return;
    pending.push({seat,token:bot.token,...appearance,emoji:allowed[Math.floor(Math.random()*allowed.length)],dueAt,handSeq:s.handSeq,matchSeq:s.matchSeq});
   });
  }
 }
 tickEmotes(now){
  const s=this.s,pending=s?.botEmoteReplies;if(!pending?.length)return false;
  if(!['play','reaction'].includes(s.phase)){s.botEmoteReplies=[];return true;}
  let changed=false;s.botEmoteReplies=pending.filter(reply=>{
   const bot=s.players[reply.seat],appearance=bot&&publicCharacter(bot,s.phase);
   if(!bot?.bot||bot.token!==reply.token||reply.handSeq!==s.handSeq||reply.matchSeq!==s.matchSeq||appearance.character!==reply.character||appearance.skin!==reply.skin||now-reply.dueAt>2000){changed=true;return false;}
   if(now<reply.dueAt)return true;
   changed=true;if((!Number.isFinite(bot.lastEmoteAt)||now-bot.lastEmoteAt>=5000)&&(CHARACTER_EMOJIS[appearance.character]||[]).includes(reply.emoji))this.emote(reply.seat,{emoji:reply.emoji});
   return false;
  });return changed;
 }
 tick(){
  const reply=this.tickRoom();
  this.captureObserverFrame();
  return reply;
 }
 tickRoom(){
  if(this.s?.botEmoteReplies?.length){const before=JSON.stringify(this.s);try{if(this.tickEmotes(Date.now()))this.save(JSON.stringify(this.s));}catch(e){this.s=JSON.parse(before);return {ok:false,error:String(e.message||e)};}}
  const s=this.s;if(s?.phase==='lobby'){if(s.resourceSetup&&Date.now()-(s.resourceSetup.updatedAt||s.resourceSetup.createdAt)>180000){delete s.resourceSetup;s.version++;this.save(JSON.stringify(s));}return {ok:true,idle:true};}if(!s||!g.RiichiAI||!['play','reaction','result'].includes(s.phase))return {ok:true,idle:true};
  let previous;
  const beforeChange=()=>{previous??=JSON.stringify(s);};
  try{
   const changed=this.presence(Date.now(),beforeChange);
   if(s.phase==='result'){
    if(this.advanceIfReady(beforeChange)||changed){s.version++;this.save(JSON.stringify(s));}
    return {ok:true,idle:true};
   }
   if(changed){s.version++;this.save(JSON.stringify(s));}
  }catch(e){if(previous)this.s=JSON.parse(previous);return {ok:false,error:String(e.message||e)};}
  if(Date.now()<Math.max(s.matchOpeningUntil||0,s.roundOpeningUntil||0))return {ok:true,idle:true};
  const i=s.phase==='play'?s.turn:s.players.findIndex((p,j)=>this.controlled(p)&&this.options(j).length);
  if(i<0||!this.controlled(s.players[i]))return {ok:true,idle:true};
  const key=[s.audioRoom,s.version,s.phase,i,s.audioSeq].join(':'),now=this._aiNow();
  if(this._aiPlan?.key!==key)this._aiPlan={key,until:now+Math.max(700+Math.floor(Math.random()*301),this.presentationLeft(Date.now()))};
  if(now<this._aiPlan.until)return {ok:true,idle:true,waitMs:this._aiPlan.until-now};
  const before=JSON.stringify(s);
  try{const action=g.RiichiAI.choose(this.view(i),s.players[i].bot?s.aiLevel:2);if(!action)return {ok:true,idle:true};this.act(i,action);s.version++;this.save(JSON.stringify(s));return {ok:true,action};}
  catch(e){this.s=JSON.parse(before);return {ok:false,error:String(e.message||e)}}
 }
 // Time the clients still need to show the newest table events. AI players act
 // only after it, so e.g. a ron never lands while the riichi effect is playing.
 // Measured on the Unity table: riichi hand + declaration effect, stick hand,
 // call shout + meld hand, kita hand with its petals.
 presentationLeft(now){
  let left=0;for(const e of this.s.audioEvents||[]){const ms=e.kind==='discard'?(e.riichi?PRESENT_MS.riichiDiscard:0):PRESENT_MS[e.kind]||0;if(ms&&Number.isFinite(e.at))left=Math.max(left,e.at+ms-now);}
  return Math.min(left,PRESENT_MS.riichiDiscard);
 }
 h(i){return M.Shoupai.fromString(this.s.players[i].hand)}
 put(i,h){this.s.players[i].hand=h.toString()}
 wind(i){return (i-this.s.dealer+this.s.n)%this.s.n}
 dir(i,from){return '_+=-'[(4+this.wind(from)-this.wind(i))%4]}
 remain(){return this.s.wall.length}
 totalKans(){return this.s.players.reduce((a,p)=>a+p.kans,0)}
 waits(h){if(h._zimo||M.Util.xiangting(h)!==0)return [];return M.Util.tingpai(h).filter(p=>!(this.s.n===3&&p[0]==='m'&&p!=='m1'&&p!=='m9'))}
 furiten(i){const p=this.s.players[i],w=this.waits(this.h(i));return p.temp||p.permanent||p.river.some(r=>w.includes(norm(r.tile)))}
 // Four copies minus this viewer's hand and public faces. Never inspect other hands or the wall.
 unseen(i,tile){
  const s=this.s,kind=norm(tile);if(s.n===3&&kind[0]==='m'&&!['m1','m9'].includes(kind))return 0;
  let seen=tiles(this.h(i)).filter(t=>norm(t)===kind).length;
  for(const p of s.players){
   seen+=p.river.filter(t=>!t.called&&norm(t.tile)===kind).length;
   if(kind==='z4')seen+=p.nuki;
  }
  // _fulou is public, including the declared identity of a concealed kan.
  for(let seat=0;seat<s.n;seat++)for(const meld of this.h(seat)._fulou)
   seen+=Array.from(meld.slice(1)).filter(d=>/[0-9]/.test(d)&&norm(meld[0]+d)===kind).length;
  // Robbing-kong/North reactions publicly declare faces before committing the meld.
  const pending=s.pending;if(pending&&pending.from!==i&&norm(pending.tile)===kind)
   seen+=pending.kind==='ankan'?4:['kakan','nuki'].includes(pending.kind)?1:0;
  seen+=s.indicators.slice(0,1+this.totalKans()).filter(t=>norm(t)===kind).length;
  return Math.max(0,4-seen);
 }
 waitInfo(i,h,discard=null,riichi=false){
  const s=this.s,p=s.players[i],waits=this.waits(h);
  const furiten=!!(p.temp||p.permanent||p.river.some(r=>waits.includes(norm(r.tile)))||(discard&&waits.includes(norm(discard))));
  const param=M.Util.hule_param({rule:RULE,menfeng:this.wind(i),zhuangfeng:Math.floor(s.round/s.n),lizhi:p.riichi||(riichi?1:0),haidi:this.remain()===0?2:0});
  // Voice hints use visible dora only. Ura and every other player's waits stay private.
  const indicators=(s.indicators||[]).slice(0,1+this.totalKans());
  param.baopai=indicators.map(t=>s.n===3&&t==='m1'?'m8':t);
  param.nuki=(p.nuki||0)*(1+indicators.filter(t=>M.Shan.zhenbaopai(t)==='z4').length);
  const details=waits.map(tile=>{
   const ron=M.Util.hule(h,tile+this.dir(i,(i+1)%s.n),param);
   const tsumoParam={...param,hupai:{...param.hupai,haidi:this.remain()===0?1:0}};
   const tsumo=M.Util.hule(h.clone().zimo(tile),null,tsumoParam);
   return {tile,ron:!!(ron&&ron.hupai),tsumo:!!(tsumo&&tsumo.hupai),yakumanRon:ron&&ron.damanguan||0,yakumanTsumo:tsumo&&tsumo.damanguan||0,ronHan:ron&&ron.fanshu||0,tsumoHan:tsumo&&tsumo.fanshu||0,remaining:this.unseen(i,tile)};
  });
  return {furiten,waits:details};
 }
 hints(i,h,options){
  if(!h)return {waitDetails:[],discardHints:[],furiten:false,yakumanIndicator:0};
  const base=h._zimo&&h._zimo.length===2?h.clone().dapai(h._zimo+'_'):h;
  const info=this.waitInfo(i,base),discardHints=[];
  if(!this.s.players[i].bot)for(const a of options.filter(a=>a.kind==='discard'||a.kind==='riichi')){
   const after=h.clone().dapai(a.id.slice(a.id.indexOf(':')+1));
   const candidate=this.waitInfo(i,after,a.tile,a.kind==='riichi');
   if(candidate.waits.length)discardHints.push({id:a.id,...candidate});
  }
  // Only this viewer's hand is evaluated. A possible discard is a chance;
  // a committed non-furiten wait is certain only when every ron/tsumo is yakuman.
  const level=hint=>hint.waits.some(w=>w.yakumanRon||w.yakumanTsumo)?(!hint.furiten&&hint.waits.every(w=>w.yakumanRon&&w.yakumanTsumo)?2:1):0;
  const yakumanIndicator=discardHints.some(candidate=>level(candidate)>0)?1:level(info);
  return {waitDetails:info.waits,discardHints,furiten:info.furiten,yakumanIndicator};
 }
 score(i,from=null,tile=null,kind='discard',sticks=0){
  const s=this.s,p=s.players[i],h=this.h(i),ron=from!==null;
  if(ron&&this.furiten(i))return null;
  const indicators=s.indicators.slice(0,1+this.totalKans()),ura=p.riichi?s.ura.slice(0,indicators.length):[];
  const mapInd=a=>a.map(t=>s.n===3&&t==='m1'?'m8':t);
  const param=M.Util.hule_param({rule:RULE,menfeng:this.wind(i),zhuangfeng:Math.floor(s.round/s.n),lizhi:p.riichi,yifa:p.ippatsu,
   qianggang:kind==='kakan',lingshang:!ron&&s.drawKind==='kan',haidi:this.remain()===0&&kind==='discard'&&s.drawKind!=='kan'?(ron?2:1):0,
   tianhu:!ron&&!s.interrupted&&p.river.length===0?(i===s.dealer?1:2):0,
   baopai:mapInd(indicators),fubaopai:mapInd(ura),changbang:s.honba,lizhibang:sticks});
  param.nuki=p.nuki*(1+indicators.concat(ura).filter(t=>M.Shan.zhenbaopai(t)==='z4').length);
  const result=M.Util.hule(h,ron?tile.slice(0,2)+this.dir(i,from):null,param);
  if(!result||!result.hupai)return null;
  if((kind==='ankan'||kind==='nuki')&&!result.hupai.some(x=>x.name.includes('国士')))return null;
  if(s.n===3){result.fenpei[this.wind(i)]+=result.fenpei[3];result.defen+=result.fenpei[3];result.fenpei[3]=0;}
  result.delta=s.players.map((_,j)=>result.fenpei[this.wind(j)]);
  return result;
 }
 options(i){
  const s=this.s;if(!s||!['play','reaction'].includes(s.phase))return [];
  if(s.phase==='reaction')return s.pending.options[i]&&!s.pending.replies[i]?s.pending.options[i]:[];
  if(i!==s.turn)return [];
  const h=this.h(i),p=s.players[i],a=(M.Game.get_dapai(RULE,h)||[]).map(v=>({id:'discard:'+v,kind:'discard',tile:v.slice(0,2)}));
  if(h._zimo&&h._zimo.length===2){
   if(this.score(i))a.push({id:'tsumo',kind:'tsumo'});
   if(!p.riichi&&h.menqian&&p.score>=1000&&this.remain()>=s.n){
    for(const x of a.filter(x=>x.kind==='discard'))if(this.waits(h.clone().dapai(x.id.slice(8))).length)a.push({id:'riichi:'+x.id.slice(8),kind:'riichi',tile:x.tile});
   }
   for(const m of M.Game.get_gang_mianzi(RULE,h,null,this.remain(),this.totalKans())||[]){
    // Compare the actual wait set as well as upstream's strict decomposition check.
    if(p.riichi&&this.waits(h.clone().dapai(h._zimo)).sort().join()!==this.waits(h.clone().gang(m)).sort().join())continue;
    a.push({id:'kan:'+m,kind:'kan',meld:m});
   }
   if(s.n===3&&h._bingpai.z[4]>0&&this.remain()>0&&(!p.riichi||h._zimo==='z4'))a.push({id:'nuki',kind:'nuki'});
   if(!s.interrupted&&p.river.length===0&&M.Game.allow_pingju(RULE,h,true))a.push({id:'abort9',kind:'abort9'});
  }
  return a;
 }
 newHand(){
  const s=this.s,wall=[];for(const suit of ['m','p','s','z'])for(let n=1;n<=(suit==='z'?7:9);n++){
   if(s.n===3&&suit==='m'&&n>1&&n<9)continue;
   for(let k=0;k<4;k++)wall.push(suit+(s.red&&suit!=='z'&&n===5&&k===0?0:n));
  }
  shuffle(wall);
  s.handSeq=(s.handSeq||0)+1;s.dealtAt=Date.now();s.roundOpeningUntil=s.dealtAt+1800;
  this.paipuHand(wall);
  s.rinshan=wall.splice(0,4);s.indicators=wall.splice(0,5);s.ura=wall.splice(0,5);s.deadFill=[];s.wall=wall;
  this.rememberTable();
  s.interrupted=false;s.phase='play';s.pending=null;s.result=null;s.log=[];s.last=null;s.turn=s.dealer;s.drawKind='normal';
  // Keep the event cursor monotonic, but never replay the previous hand's calls.
  s.audioEvents=[];this._aiPlan=null;
  for(let i=0;i<s.n;i++){let p=s.players[i],dealt=wall.splice(0,13);Object.assign(p,{dealt,hand:new M.Shoupai(dealt).toString(),river:[],riichi:0,riichiOrder:0,ippatsu:false,nuki:0,temp:false,permanent:false,kans:0,ready:false});}
  this.paipuEvent('i');
  this.draw(s.dealer,'normal',true);
 }
 log(text){this.s.log.push(text);if(this.s.log.length>12)this.s.log.shift()}
 interrupt(){this.s.interrupted=true;this.s.players.forEach(p=>p.ippatsu=false)}
 draw(i,kind='normal',opening=false){
  const s=this.s;if(!s.wall.length)return this.exhaust();
  s.turn=i;s.phase='play';s.pending=null;s.drawKind=kind;let tile;
  const liveIndex=14+13*s.n+s.wall.length-1;
  const index=kind==='kan'?4-s.rinshan.length:liveIndex;
  if(kind==='kan'){check(s.rinshan.length,'岭上牌不足');tile=s.rinshan.shift();s.deadFill.push(s.wall.pop());}else tile=s.wall.pop();
  this.put(i,this.h(i).zimo(tile));s.players[i].temp=false;
  if(opening){s.players[i].dealt.push(tile);this.log('开局');}
  this.paipuEvent('m',i,kind,index,kind==='kan'?liveIndex:null);
 }
 react(from,tile,kind='discard',meld=null,riichi=false){
  const s=this.s,options={},replies={};s.phase='reaction';s.pending={from,tile,kind,meld,riichi,options,replies};
  for(let d=1;d<s.n;d++){
   const i=(from+d)%s.n,h=this.h(i),a=[];
   if(this.score(i,from,tile,kind))a.push({id:'ron',kind:'ron'});
   if(kind==='discard'&&this.remain()>0){
    const t=tile+this.dir(i,from);
    if(s.n===4&&d===1)for(const m of M.Game.get_chi_mianzi(RULE,h,t,this.remain())||[])a.push({id:'chi:'+m,kind:'chi',meld:m});
    for(const m of M.Game.get_peng_mianzi(RULE,h,t,this.remain())||[])a.push({id:'pon:'+m,kind:'pon',meld:m});
    for(const m of M.Game.get_gang_mianzi(RULE,h,t,this.remain(),this.totalKans())||[])a.push({id:'minkan:'+m,kind:'minkan',meld:m});
   }
   if(a.length)options[i]=a.concat({id:'pass',kind:'pass'});
   else this.missed(i,tile,kind);
  }
  const waiting=Object.keys(options).map(Number);
  if(kind==='discard'){
   const p=s.players[from],r=p.river[p.river.length-1];
   this.paipuEvent('d',from,tile,!!r?.tsumogiri,riichi?p.riichi:0,p.river.length-1,waiting);
  }else this.paipuEvent('k',kind,from,tile,meld,waiting);
  if(!Object.keys(options).length)this.resolve();
 }
 missed(i,tile,kind){
  const p=this.s.players[i];
  if(this.waits(this.h(i)).includes(norm(tile))){
   // Closed-kan and North can only be robbed by kokushi; other shapes are not passed wins.
   if(kind==='ankan'||kind==='nuki'){if(!M.Util.hule_mianzi(this.h(i),tile+this.dir(i,this.s.pending.from)).some(m=>m.length===13))return;}
   p.temp=true;if(p.riichi)p.permanent=true;
  }
 }
 resolve(){
  const s=this.s,q=s.pending,{from,tile,kind}=q,order=Array.from({length:s.n-1},(_,d)=>(from+d+1)%s.n),wins=order.filter(i=>q.replies[i]==='ron');
  if(wins.length===3)return this.abort('三家和（同时三家荣和）');
  if(wins.length)return this.win(wins,from,tile,kind);
  if(kind!=='discard'){
   this.interrupt();const h=this.h(from);s.phase='play';s.pending=null;
   if(kind==='nuki'){
    h.decrease('z',4);h._zimo=null;this.put(from,h);s.players[from].nuki++;
    this.sound('nuki',from,'z4',false,s.players[from].nuki);this.log(s.players[from].name+' 拔北');
    this.paipuEvent('n',from);this.draw(from,'nuki');
   }else {
    h.gang(q.meld);this.put(from,h);s.players[from].kans++;
    const index=h._fulou.indexOf(q.meld);
    this.sound('kan',from,q.meld.slice(0,2),false,0,null,{value:q.meld,kind,index,from});this.log(s.players[from].name+' 开杠');
    this.paipuEvent('c',kind,from,q.meld,index,from,null,4+this.totalKans());this.draw(from,'kan');
   }
   return;
  }
  if(q.riichi){s.players[from].score-=1000;s.sticks++;this.sound(s.players[from].riichi===2?'double-riichi':'riichi',from);this.sound('riichi-stick',from);s.players[from].riichiOrder=s.audioSeq;this.paipuEvent('r',from);if(s.n===4&&s.players.every(p=>p.riichi))return this.abort('四家立直');}
  if(s.n===4&&!s.interrupted&&s.players.every(p=>p.river.length===1)&&s.players.every(p=>/^z[1-4]$/.test(p.river[0].tile)&&p.river[0].tile===tile))return this.abort('四风连打');
  if(this.totalKans()===4&&Math.max(...s.players.map(p=>p.kans))<4)return this.abort('四杠散了');
  if(!this.remain())return this.exhaust();
  const caller=order.find(i=>/^(pon|minkan):/.test(q.replies[i]||''))??order.find(i=>/^chi:/.test(q.replies[i]||''));
  if(caller!==undefined){
   const action=q.replies[caller],[call,m]=action.split(':'),kan=call==='minkan';
   this.interrupt();this.put(caller,this.h(caller).fulou(m));
   const index=this.h(caller)._fulou.length-1,riverIndex=s.players[from].river.length-1;
   this.sound(kan?'kan':call,caller,tile,false,0,null,{value:m,kind:call,index,from});
   s.players[from].river[riverIndex].called=true;
   s.turn=caller;s.pending=null;s.phase='play';s.drawKind='call';this.log(s.players[caller].name+' '+({pon:'碰',chi:'吃',minkan:'明杠'}[call]));
   if(kan)s.players[caller].kans++;
   this.paipuEvent('c',call,caller,m,index,from,riverIndex,kan?4+this.totalKans():null);
   if(kan)this.draw(caller,'kan');
  }else this.draw((from+1)%s.n);
 }
 win(winners,from=null,tile=null,kind='discard'){
  const s=this.s,delta=s.players.map(()=>0),details=[];
  for(let k=0;k<winners.length;k++){
   const i=winners[k],r=this.score(i,from,tile,kind,k===0?s.sticks:0);check(r,'和牌条件已变化');
   const winTile=from===null?this.h(i)._zimo:tile,winFrom=from===null?i:from,winSource=from===null?'tsumo':kind;
   const handTiles=tiles(this.h(i));if(from===null){const at=handTiles.lastIndexOf(winTile);if(at>=0)handTiles.splice(at,1);}
    const yaku=r.hupai.map(y=>({name:yakuName(y.name),han:typeof y.fanshu==='number'?y.fanshu:0,yakuman:typeof y.fanshu==='string'?(y.fanshu.match(/\*/g)||[]).length:0}));
    const limit=r.damanguan?(r.damanguan===1?'役满':r.damanguan+'倍役满'):r.fanshu>=13?'累计役满':r.fanshu>=11?'三倍满':r.fanshu>=8?'倍满':r.fanshu>=6?'跳满':r.fanshu>=5||(r.fanshu===4&&r.fu>=40)||(r.fanshu===3&&r.fu>=70)?'满贯':'';
    this.sound(from===null?'tsumo':'ron',i,winTile,false,0,{from:winFrom,kind:winSource});r.delta.forEach((v,j)=>delta[j]+=v);details.push({seat:i,from:winFrom,winSource,tiles:handTiles,melds:this.h(i)._fulou.slice(),yaku,limit,name:s.players[i].name,hand:s.players[i].hand,tile:from===null?this.h(i)._zimo:tile,ron:from!==null,score:r,nuki:s.players[i].nuki,ura:s.players[i].riichi?s.ura.slice(0,1+this.totalKans()):[]});
  }
  s.sticks=0;this.finish({title:from===null?'自摸':winners.length===2?'双响 · 荣和':'荣和',delta,details,repeat:winners.includes(s.dealer),draw:false});
 }
 abort(title,seat=null){this.finish({title,delta:this.s.players.map(()=>0),details:[],repeat:true,draw:true,abort:true,...(seat===null?{}:{abortHand:{seat,tiles:tiles(this.h(seat))}})})}
 exhaust(){
  const s=this.s,tenpai=s.players.map((_,i)=>this.waits(this.h(i)).length>0),nagashi=[];
  for(let i=0;i<s.n;i++)if(s.players[i].river.length&&s.players[i].river.every(r=>!r.called&&(r.tile[0]==='z'||/[19]/.test(r.tile[1]))))nagashi.push(i);
  const delta=s.players.map(()=>0);let title='荒牌流局';
  if(nagashi.length){title='流局满贯';for(const i of nagashi)for(let j=0;j<s.n;j++)if(i!==j){const amt=(i===s.dealer||j===s.dealer?4000:2000);delta[i]+=amt;delta[j]-=amt;}}
  else{const n=tenpai.filter(Boolean).length,pool=s.n===3?2000:3000;if(n&&n<s.n)tenpai.forEach((yes,i)=>delta[i]=yes?pool/n:-pool/(s.n-n));}
  const drawDetails=s.players.map((p,i)=>({seat:i,tenpai:tenpai[i],tiles:tenpai[i]?tiles(this.h(i)):[],waits:tenpai[i]?this.waits(this.h(i)):[]}));
  this.finish({title,delta,details:[],drawDetails,tenpai,revealed:s.players.map((p,i)=>tenpai[i]?p.hand:null),nagashi,repeat:tenpai[s.dealer],draw:true});
 }
 finish(result){
  const s=this.s;result.delta.forEach((v,i)=>s.players[i].score+=v);s.phase='result';s.result=result;s.resultFinishedAt=Date.now();s.pending=null;s.players.forEach(p=>p.ready=!!p.bot);this.log(result.title);
  const last=s.round>=s.rounds*s.n-1,target=s.n===3?40000:30000,top=Math.max(...s.players.map(p=>p.score));
  result.matchOver=s.players.some(p=>p.score<0)||(!result.abort&&last&&((!result.repeat&&top>=target)||(result.repeat&&s.players[s.dealer].score>=target&&s.players[s.dealer].score===top)));
  // At most one extra wind, with North as the final wind for a full match.
  if(s.round>=Math.min(s.rounds+1,4)*s.n-1&&!result.repeat)result.matchOver=true;
  this.recordHand(result);
  if(!result.matchOver){this.sealPaipu(result);return;}
  for(const p of s.players)if(!p.bot)this.refreshTableCard(p);
  // Equal scores rank by seat order from the first dealer; leftover deposits go to first place.
  const order=s.players.map((p,seat)=>seat).sort((a,b)=>s.players[b].score-s.players[a].score||(a-s.initialDealer+s.n)%s.n-(b-s.initialDealer+s.n)%s.n);
  if(s.sticks){const leader=order[0];s.players[leader].score+=s.sticks*1000;result.delta[leader]+=s.sticks*1000;s.sticks=0;}
  result.rules={n:s.n,rounds:s.rounds,start:s.n===3?35000:25000,category:s.lobbyCategory||'friend',initialDealer:s.initialDealer};
  result.standings=s.players.map((p,seat)=>({seat,place:order.indexOf(seat)+1,score:p.score,bot:!!p.bot,stats:s.matchStats?.[seat]||null}));
  this.sealPaipu(result);
 }
 titleFact(stats,name,value=1,max=false){stats.titleFacts??=[];let f=stats.titleFacts.find(x=>x.name===name);if(!f)stats.titleFacts.push(f={name,value:0});f.value=max?Math.max(f.value,value):f.value+value;}
 // Per-seat statistics for the finished match; profiles keep only their own seat.
 recordHand(result){
  const s=this.s;if(!s.matchStats||s.matchStats.length!==s.n)s.matchStats=s.players.map(emptyStats);
  const dealIns=new Set();
  s.players.forEach((p,i)=>{const x=s.matchStats[i];x.hands++;if(p.riichi)x.riichi++;if(p.riichi===2)x.highlights.doubleRiichi++;if(p.hand&&this.h(i)._fulou.some(m=>/[+=-]/.test(m)))x.calls++;});
  for(const d of result.details||[]){
   const x=s.matchStats[d.seat],r=d.score||{};x.wins++;if(!d.ron)x.tsumo++;else dealIns.add(d.from);
   x.winTurns+=s.players[d.seat].river.length+(d.ron?0:1);x.winPoints+=r.defen||0;if(d.yaku.some(y=>y.name==='里宝牌'&&y.han>0))x.ura++;
   if(r.damanguan)x.highlights.yakuman++;else if(d.limit==='累计役满')x.highlights.kazoe++;else if(d.limit==='三倍满')x.highlights.sanbaiman++;else if(d.limit==='倍满')x.highlights.baiman++;
   for(const y of d.yaku||[])this.titleFact(x,'yaku:'+y.name);
   const bonus=(d.yaku||[]).filter(y=>['宝牌','赤宝牌','里宝牌','拔北宝牌'].includes(y.name)).reduce((sum,y)=>sum+(y.han||0),0);
   this.titleFact(x,'bonus',bonus);this.titleFact(x,'bonusMax',bonus,true);this.titleFact(x,'limit:'+d.limit);
   for(const wind of ['东','南','西','北'])if((d.yaku||[]).some(y=>(y.name==='场风 '+wind||y.name==='自风 '+wind||y.name==='场风'+wind||y.name==='自风'+wind)))this.titleFact(x,'wind:'+wind);
   const hand={tiles:d.tiles.slice(),melds:d.melds.slice(),tile:d.tile,ron:d.ron,limit:d.limit,yaku:d.yaku.map(y=>({...y})),fanshu:typeof r.fanshu==='number'?r.fanshu:0,fu:r.fu||0,damanguan:r.damanguan||0,defen:r.defen||0};
   if(!x.best||better(hand,x.best))x.best=hand;
  }
  for(const i of dealIns)s.matchStats[i].dealIns++;
  for(const i of result.nagashi||[])s.matchStats[i].highlights.nagashi++;
 }
 act(i,id){
  const s=this.s;check(this.options(i).some(a=>a.id===id),'此操作当前不可用');
  if(s.phase==='reaction'){
   s.pending.replies[i]=id;if(id!=='ron')this.missed(i,s.pending.tile,s.pending.kind);
   this.paipuEvent('p',i,id);
   if(Object.keys(s.pending.options).every(k=>s.pending.replies[k]))this.resolve();return;
  }
  const h=this.h(i),p=s.players[i];
  if(id==='tsumo')return this.win([i]);
  if(id==='abort9')return this.abort('九种九牌',i);
  if(id==='nuki')return this.react(i,'z4','nuki');
  if(id.startsWith('kan:')){const m=id.slice(4),kind=/[+=-]/.test(m)?'kakan':'ankan';return this.react(i,m[0]+m.slice(-1),kind,m);}
  const riichi=id.startsWith('riichi:'),t=id.slice(id.indexOf(':')+1),tile=t.slice(0,2);
  p.ippatsu=false;
  if(riichi){p.riichi=!s.interrupted&&p.river.length===0?2:1;p.ippatsu=true;}
  this.put(i,h.dapai(t+(riichi?'*':'')));p.river.push({tile,riichi,tsumogiri:t.includes('_'),called:false});s.last={from:i,tile};
  this.sound('discard',i,tile,riichi);this.log(p.name+(riichi?' 立直':'')+' 打 '+tile);this.react(i,tile,'discard',null,riichi);
 }
 view(i){
  const s=this.s;if(!s)return {phase:'empty'};
  if(i<0)return {phase:'join',n:s.n,count:s.players.length,started:s.phase!=='lobby'};
  const h=s.players[i].hand?this.h(i):null,options=this.options(i);
  const hints=['play','reaction'].includes(s.phase)?this.hints(i,h,options):{waitDetails:[],discardHints:[],furiten:false};
  return {resourceProtocol:s.resourceProtocol||0,resourceSetup:this.resourceView(),resourcePeers:s.players.filter(p=>!p.bot&&p.resourceShare).map(p=>({...p.resourceShare,name:p.name,seat:s.players.indexOf(p)})),phase:s.phase,version:s.version,you:i,host:i===0,n:s.n,pin:s.pin,round:s.round,rounds:s.rounds,aiLevel:s.aiLevel||2,idleSeconds:s.idleSeconds===0?0:120,dealer:s.dealer,honba:s.honba,sticks:s.sticks,turn:s.turn,lobby:{category:s.lobbyCategory||'friend',red:s.red!==false,managed:!!s.lobbyFlow},spectate:spectateSetting(s),createdAt:s.createdAt,
   audioRoom:s.audioRoom||s.pin,audioSeq:s.audioSeq||0,audioEvents:s.audioEvents||[],emoteSeq:s.emoteSeq||0,emotes:(s.emotes||[]).filter(e=>Date.now()-e.at<5000).map(e=>({...e,ageMs:Math.max(0,Date.now()-e.at)})),emoteCooldownMs:Math.max(0,5000-(Date.now()-(s.players[i].lastEmoteAt||0))),remaining:s.wall?s.wall.length:0,indicators:s.indicators?s.indicators.slice(0,1+this.totalKans()):[],last:s.last,
   players:s.players.map((p,j)=>({...publicCharacter(p,s.phase,!!s.resourceSetup),name:p.name,avatar:p.avatar||"",profile:!p.bot&&p.profile||null,bot:!!p.bot,aiLevel:p.bot?(s.aiLevel||2):0,auto:!!p.auto,autoReason:p.autoReason||'',takeoverMask:!!p.departed||!!p.auto&&['offline','timeout'].includes(p.autoReason),score:p.score,wind:this.wind(j),riichi:p.riichi,riichiOrder:p.riichiOrder||0,nuki:p.nuki,river:p.river,melds:p.hand?this.h(j)._fulou:[],count:p.hand?tiles(this.h(j)).length:0,ready:p.ready,online:p.bot||!p.away&&Date.now()-(this.seen[p.token]||0)<12000})),
   handSeq:s.handSeq||0,dealtAt:s.dealtAt||0,matchSeq:s.matchSeq||0,matchStartedAt:s.matchStartedAt||0,openingHand:(s.players[i].dealt||[]).slice(),
   hand:h?tiles(h):[],drawn:h&&h._zimo&&h._zimo.length===2?h._zimo:null,options,furiten:hints.furiten,waits:h?this.waits(h):[],waitDetails:hints.waitDetails,discardHints:hints.discardHints,yakumanIndicator:hints.yakumanIndicator||0,
   recovery:s.players[i].recovery,log:s.log||[],result:this.resultFor(s.players[i]),pending:s.pending?{from:s.pending.from,tile:s.pending.tile,kind:s.pending.kind,riichi:!!s.pending.riichi,waiting:Object.keys(s.pending.options).filter(k=>!s.pending.replies[k]).map(Number)}:null,
   paipuMatches:(s.paipuArchive||[]).filter(x=>x.record&&x.seats[i]===s.players[i].token&&!s.players[i].bot&&!s.players[i].departed).map(x=>x.matchSeq),
   ...(s.phase==='lobby'?{lobby:{category:s.lobbyCategory||'friend',red:s.red!==false,managed:!!s.lobbyFlow},players:s.players.map((p,j)=>({...publicCharacter(p,s.phase,!!s.resourceSetup),name:p.name,avatar:p.avatar||'',profile:!p.bot&&p.profile||null,bot:!!p.bot,aiLevel:p.bot?(s.aiLevel||2):0,score:p.score,wind:this.wind(j),riichi:p.riichi,riichiOrder:p.riichiOrder||0,nuki:p.nuki,river:p.river,melds:[],count:0,ready:p.bot||j===0||!!p.lobbyReady,online:p.bot||Date.now()-(this.seen[p.token]||0)<12000}))}:{})};
 }
 dispatch(req){
  if(req?.op==='paipu')return this.paipuRequest(req);
  if(['spectate','spectatorState','spectatorLeave'].includes(req?.op)||req?.op==='playerCard'&&req.spectatorToken){
   return this.observerRequest(req);
  }
  if(req?.spectatorToken||typeof req?.token==='string'&&req.token.startsWith('ob_'))
   return failure('SPECTATE_READ_ONLY','观战会话仅可查看牌桌');
  if(req?.op==='join'&&(req.requireLobby===true||req.roomId)){
   const s=this.s;
   if(!s||req.roomId!==s.audioRoom||String(req.pin)!==s.pin)return failure('ROOM_CHANGED','房间已关闭或变更');
   if(req.requireLobby===true){
    if(s.phase!=='lobby')return failure('ROOM_STARTED','房间已经开局');
    if(s.players.length>=s.n)return failure('ROOM_FULL','房间已满');
   }
  }
  if(req?.op==='playerCard'){
   const players=this.s?.players;
   const viewer=players?.findIndex(p=>!p.bot&&p.token===req.token)??-1;
   if(viewer<0||this.s.phase==='lobby')return failure('CARD_FORBIDDEN','仅同桌玩家可查询');
   const card=Number.isInteger(req.seat)&&req.seat!==viewer&&players[req.seat]&&tableCard(players[req.seat]);
   return card?{ok:true,publicCard:card}:failure('CARD_UNAVAILABLE','该座位没有可查看的玩家资料');
  }
  const reply=this.dispatchRoom(req);
  this.captureObserverFrame();
  return reply;
 }
 dispatchRoom(req){
  let before=this.s?JSON.stringify(this.s):null;const waitingBefore={...this._waiting};
  try{
   check(req&&typeof req.op==='string','请求格式错误');let s=this.s;
   let i=s?s.players.findIndex(p=>!p.bot&&p.token===req.token):-1;
   if(i>=0&&this.acknowledgeRecent(s.players[i],req.recentOpponentsAck))before=JSON.stringify(s);
   if(i>=0&&req.userActive===true){const p=s.players[i];p.lastInputAt=Date.now();if(p.autoReason==='timeout'){p.auto=false;p.autoReason='';s.version++;this.paipuSeatChange(i);}const active=JSON.stringify(s);this.save(active);before=active;}
   if(req.op==='discover')return {ok:!!s&&String(req.pin)===s.pin};
   if(req.op==='hostSession'){check(req.host===this.host,'仅本机可查询');return s?{ok:true,token:s.players[0].token,state:this.view(0)}:{ok:true,state:{phase:'empty'}};}
   if(req.op==='peek')return {ok:true,state:this.view(i)};
   if(req.op==='recoverHost'){check(req.host===this.host,'仅本机房主可恢复');check(s,'尚无房间');return {ok:true,token:s.players[0].token,state:this.view(0)}}
   if(req.op==='state'){if(i>=0)this.seen[req.token]=Date.now();return {ok:true,state:this.view(i)}}
   if(req.op==='create'){
    check(req.host===this.host,'请在房主手机 App 内创建房间');if(s)return {ok:false,code:'ROOM_ACTIVE',error:'当前有未结束的房间',token:s.players[0].token,state:this.view(0)};check(req.n===3||req.n===4,'仅支持三人或四人');
    const aiLevel=req.aiLevel===undefined?1:req.aiLevel;check(aiLevel===1||aiLevel===2,'电脑强度仅支持简单或普通');
    const spectate=req.spectate===undefined?0:req.spectate;
    if(!SPECTATE_DELAYS.includes(spectate))return failure('SPECTATE_SETTING','无效的观战设置');
    const p=player(String(req.name||'房主').slice(0,12));p.resourceProtocol=req.resourceProtocol===1?1:0;p.avatar=avatar(req.avatar===undefined?'':req.avatar);Object.assign(p,characterSelection(req));rollCharacter(p);
    updatePublicCard(p,req.publicCard);
    this.s={schema:1,audioRoom:randomHex(8),audioSeq:0,audioEvents:[],createdAt:Date.now(),spectate,n:req.n,rounds:req.rounds===1?1:req.rounds===4?4:2,aiLevel,idleSeconds:req.idleSeconds===0?0:120,red:req.red!==false,pin:String(parseInt(randomHex(4),16)%900000+100000),players:[p],phase:'lobby',version:1,dealer:0,round:0,honba:0,sticks:0,
     resourceProtocol:req.resourceProtocol===1?1:0,resourceRevision:0,lobbyFlow:req.lobbyFlow===true,lobbyCategory:['friend','ranked','competition'].includes(req.category)?req.category:'friend'};
    this.configureBots(req);if(req.bots===true)while(this.s.players.length<this.s.n)this.addBot();
    this.save(JSON.stringify(this.s));this.seen[p.token]=Date.now();return {ok:true,token:p.token,state:this.view(0)};
   }
   check(s,'房主尚未创建房间');
   if(req.op==='join'){
    let characterNewSeat=false;
    const oldControl=i>=0?JSON.stringify(paipuControl(s.players[i])):null;
    check(String(req.pin)===s.pin,'房间码不正确');
    if(i>=0){s.players[i].auto=false;s.players[i].autoReason='';s.players[i].away=false;s.players[i].departed=false;delete this._waiting[req.token];s.version++;}
    else if(req.recovery){i=s.players.findIndex(p=>!p.bot&&p.recovery===String(req.recovery).trim().toLowerCase());check(i>=0,'座位凭据失效');}
    else {
     characterNewSeat=true;
     const name=String(req.name||'牌友').trim().slice(0,12);check(name,'请填写昵称');check(!s.players.some(p=>!p.bot&&p.name===name),'昵称已有人使用');
     if(s.phase==='lobby'){check(s.players.length<s.n,'房间已满');s.players.push(player(name));i=s.players.length-1;}
     else {i=s.players.findIndex((p,j)=>j>0&&p.bot);check(i>=0,'当前没有可接替的电脑座位');const p=s.players[i];delete p.publicCard;delete p.profile;delete p.recentAck;Object.assign(p,{name,token:randomHex(18),recovery:randomHex(6),requests:[],avatar:'',bot:false,auto:false,autoReason:'',away:false,departed:false,ready:false});}
     s.version++;
    }
    Object.assign(s.players[i],{auto:false,autoReason:'',away:false,departed:false,lastInputAt:Date.now()});if(req.avatar!==undefined)s.players[i].avatar=avatar(req.avatar);
    if(req.character&&(s.phase==='lobby'||characterNewSeat)){Object.assign(s.players[i],characterSelection(req));rollCharacter(s.players[i]);if(s.phase!=='lobby')freezeCharacter(s.players[i]);}
    updatePublicCard(s.players[i],req.publicCard);
    if(characterNewSeat||oldControl!==JSON.stringify(paipuControl(s.players[i])))this.paipuSeatChange(i,characterNewSeat);
    s.players[i].resourceProtocol=req.resourceProtocol===1?1:0;if(characterNewSeat)delete s.resourceSetup;this.save(JSON.stringify(s));this.seen[s.players[i].token]=Date.now();return {ok:true,token:s.players[i].token,state:this.view(i)};
   }
   check(i>=0,'座位凭据失效');
   this.seen[req.token]=Date.now();
   if(req.id&&s.players[i].requests.includes(req.id))return {ok:true,state:this.view(i)};
   // Session controls are version-independent: a moving bot must not make
   // returning or leaving the table fail due to an unrelated version change.
   if(['resume','presence','autoPlay','leaveMatch','activity'].includes(req.op)){
    const p=s.players[i];
    const oldControl=JSON.stringify(paipuControl(p));
    if(req.op==='leaveMatch'){
     if(i===0){this.s=null;this.save('');return {ok:true,state:{phase:'empty'}};}
     if(s.phase==='lobby'){s.players.splice(i,1);delete s.resourceSetup;}
     else {if(!s.result?.matchOver)this.refreshTableCard(p);delete p.publicCard;delete p.recentAck;Object.assign(p,{bot:true,auto:false,autoReason:'',away:false,departed:true,token:randomHex(18),recovery:'',ready:true});this.paipuSeatChange(i,true);}
     s.version++;this.save(JSON.stringify(s));return {ok:true,state:{phase:'empty'}};
    }
    if(req.op==='resume'){check(!req.room||req.room===s.audioRoom,'牌局已取消');p.auto=false;p.autoReason='';p.away=false;delete p.awaySince;p.departed=false;p.lastInputAt=Date.now();if(s.phase==='result')p.ready=false;delete this._waiting[req.token];}
    else if(req.op==='presence'){const away=req.present===false;if(away){if(!p.away||!Number.isFinite(p.awaySince))p.awaySince=Date.now();}else{delete p.awaySince;if(!p.auto)p.lastInputAt=Date.now();}p.away=away;}
    else if(req.op==='activity'){p.lastInputAt=Date.now();if(p.autoReason==='timeout'){p.auto=false;p.autoReason='';}}
    else {check(['play','reaction'].includes(s.phase),'当前不能切换接管');p.auto=req.enabled===true;p.autoReason=p.auto?'manual':'';p.away=false;p.lastInputAt=Date.now();delete this._waiting[req.token];}
    if(oldControl!==JSON.stringify(paipuControl(p)))this.paipuSeatChange(i);
    s.version++;this.save(JSON.stringify(s));return {ok:true,state:this.view(i)};
   }
   if(!['emote','resourceAck','resourceOffer','cancelResourceSetup','profile','ready','character'].includes(req.op))check(Number.isInteger(req.version)&&req.version===s.version,'牌桌已更新，请重新选择');
   if(req.op==='emote'){
    this.emote(i,req);if(req.id){s.players[i].requests.push(String(req.id).slice(0,80));s.players[i].requests=s.players[i].requests.slice(-32);}this.save(JSON.stringify(s));return {ok:true,state:this.view(i)};
   }
   // Resource reports are public cosmetics only, independent of turn versions.
   if(req.op==='resourceOffer'){
    const offer=req.resourceShare||{};check(Number.isInteger(offer.port)&&offer.port>=1024&&offer.port<=65535&&/^[a-f0-9]{32}$/.test(offer.ticket),'资源分享信息无效');check(Array.isArray(offer.hashes)&&offer.hashes.length<=1024&&offer.hashes.every(h=>/^[a-f0-9]{64}$/.test(h)),'资源清单无效');
    const address=String(req.peerAddress||'127.0.0.1').replace(/^::ffff:/,'');check(/^(127\.|10\.|192\.168\.|172\.(1[6-9]|2[0-9]|3[01])\.)/.test(address),'资源分享地址无效');s.players[i].resourceShare={address,port:offer.port,ticket:offer.ticket,hashes:[...new Set(offer.hashes)]};this.save(JSON.stringify(s));return {ok:true,state:this.view(i)};
   }
   if(req.op==='resourceAck'){
    check(s.phase==='lobby'&&s.resourceSetup&&req.setupRevision===s.resourceSetup.revision,'资源准备已更新');check(req.resourceProgress===undefined||Number.isInteger(req.resourceProgress)&&req.resourceProgress>=0&&req.resourceProgress<=100,'资源进度无效');
    check(['pending','downloading','ready','fallback'].includes(req.resourceStatus),'资源确认状态无效');const keys=req.fallbackCharacters||[];check(Array.isArray(keys)&&keys.every(k=>s.resourceSetup.choices.some(c=>c.character===k)),'替代角色无效');const outfits=req.fallbackWardrobes||[];check(Array.isArray(outfits)&&outfits.length<=128&&outfits.every(id=>(s.resourceSetup.wardrobes||s.players.map(p=>p.matchWardrobe||p.wardrobe||{})).some(w=>Object.values(w).includes(id))),'替代装扮无效');s.resourceSetup.confirmations[req.token]={state:req.resourceStatus,progress:['ready','fallback'].includes(req.resourceStatus)?100:(req.resourceProgress||0),fallback:keys,fallbackWardrobes:[...new Set(outfits)]};s.resourceSetup.updatedAt=Date.now();this.save(JSON.stringify(s));return {ok:true,state:this.view(i)};
   }
   if(req.op==='cancelResourceSetup'){check(i===0&&s.phase==='lobby','仅房主可取消开局准备');delete s.resourceSetup;this.save(JSON.stringify(s));return {ok:true,state:this.view(i)};}
   if(req.op==='prepareResources'){
    check(i===0&&s.phase==='lobby','仅房主可准备开局');if(req.fillBots===true){this.configureBots(req);while(s.players.length<s.n)this.addBot();}check(s.players.length===s.n,'还有空座位');check(!s.lobbyFlow||s.players.every((p,j)=>p.bot||j===0||p.lobbyReady),'请等待所有玩家准备');
    if(!s.resourceSetup){s.players.forEach(freezeCharacter);s.resourceRevision=(s.resourceRevision||0)+1;s.resourceSetup={revision:s.resourceRevision,createdAt:Date.now(),choices:s.players.map(p=>({character:p.matchCharacter,skin:p.matchSkin})),wardrobes:s.players.map(p=>({...p.matchWardrobe})),confirmations:{}};}
    this.save(JSON.stringify(s));return {ok:true,state:this.view(i)};
   }
   // Waiting-room operations terminate here. No action, scoring, deal or table
   // transition implementation below is changed by the new lobby workflow.
   if(['lobbyReady','kick','leaveLobby','closeLobby'].includes(req.op)){
    check(s.phase==='lobby','仅可在开局前管理房间');
    if(req.op==='lobbyReady'){if(req.ready!==true)delete s.resourceSetup;check(i!==0,'房主无需准备');s.players[i].lobbyReady=req.ready===true;}
    else if(req.op==='kick'){delete s.resourceSetup;
     check(i===0,'仅房主可踢出玩家');check(Number.isInteger(req.seat)&&req.seat>0&&req.seat<s.players.length,'不能踢出房主或空座位');s.players.splice(req.seat,1);
    }else if(req.op==='leaveLobby'){delete s.resourceSetup;
     check(i!==0,'房主请解散房间');s.players.splice(i,1);s.version++;this.save(JSON.stringify(s));return {ok:true,state:{phase:'empty'}};
    }else{check(i===0,'仅房主可解散房间');this.s=null;this.save('');return {ok:true,state:{phase:'empty'}};}
    if(req.id){s.players[i].requests.push(String(req.id).slice(0,80));s.players[i].requests=s.players[i].requests.slice(-32);}
    s.version++;this.save(JSON.stringify(s));return {ok:true,state:this.view(i)};
   }
   if(req.op==='start'&&s.lobbyFlow)check(s.players.every((p,j)=>p.bot||j===0||p.lobbyReady),'请等待所有玩家准备');
   if(req.op==='character'){check(!s.resourceSetup,'请先取消开局准备再切换雀士');check(s.phase==='lobby','出战雀士在本局结束前固定');Object.assign(s.players[i],characterSelection(req));rollCharacter(s.players[i]);}
   else if(req.op==='profile'){if(req.avatar!==undefined)s.players[i].avatar=avatar(req.avatar);const profile=rankProfile(req.profile);if(profile)s.players[i].profile=profile;updatePublicCard(s.players[i],req.publicCard);}
   else if(req.op==='addBot'||req.op==='fillBots'){delete s.resourceSetup;check(i===0&&s.phase==='lobby','仅房主可在开局前添加 AI');this.configureBots(req);this.addBot();if(req.op==='fillBots')while(s.players.length<s.n)this.addBot();}
   else if(req.op==='removeBot'){delete s.resourceSetup;check(i===0&&s.phase==='lobby','仅房主可在开局前移除 AI');check(Number.isInteger(req.seat)&&s.players[req.seat]?.bot,'该座位不是 AI');s.players.splice(req.seat,1);}
   else if(req.op==='start'){check(i===0&&s.phase==='lobby','仅房主可开局');const prepared=s.resourceSetup;if(s.resourceProtocol===1){check(prepared&&req.setupRevision===prepared.revision,'请先完成资源准备');check(this.resourcesReady(),'请等待资源下载或选择一姬替代');}if(req.fillBots===true){this.configureBots(req);while(s.players.length<s.n)this.addBot();}check(s.players.length===s.n,'还有空位，可添加 AI 后开局');s.players=shuffle(s.players); // Keep host identity separate from seat ordering.
    // Host remains player 0; randomize dealer instead, so management rights never move.
    const hostIndex=s.players.findIndex(p=>p.token===req.token);[s.players[0],s.players[hostIndex]]=[s.players[hostIndex],s.players[0]];
    s.matchSeq=(s.matchSeq||0)+1;s.matchStartedAt=Date.now();s.matchOpeningUntil=s.matchStartedAt+6000;s.players.forEach(p=>{p.lastInputAt=s.matchOpeningUntil;if(!prepared)freezeCharacter(p);});
    delete s.resourceSetup;s.dealer=parseInt(randomHex(2),16)%s.n;s.initialDealer=s.dealer;s.players.forEach(p=>p.score=s.n===3?35000:25000);s.matchStats=s.players.map(emptyStats);this.beginPaipu();this.newHand();
   }else if(req.op==='action'){this.act(i,req.action);const p=s.players[i],auto=p.auto;p.auto=false;p.autoReason='';p.lastInputAt=Date.now();p.away=false;delete this._waiting[req.token];if(auto)this.paipuSeatChange(i);}
   else if(req.op==='ready'){check(s.phase==='result','当前不在结算阶段');check(!req.handSeq||req.handSeq===s.handSeq,'结算已更新');s.players[i].ready=true;this.advanceIfReady(undefined,req.userActive===true);}
   else if(req.op==='next'){
    check(i===0&&s.phase==='result'&&s.players.every(p=>p.ready),'请等待所有玩家确认结算');
    this.advanceResult();
   }else if(req.op==='close'){check(i===0,'仅房主可结束牌桌');this.s=null;this.save('');return {ok:true,state:{phase:'empty'}};}
   else throw Error('未知操作');
   i=s.players.findIndex(p=>p.token===req.token);
   if(req.id){s.players[i].requests.push(String(req.id).slice(0,80));s.players[i].requests=s.players[i].requests.slice(-32);}
   s.version++;this.save(JSON.stringify(s));return {ok:true,state:this.view(i)};
  }catch(e){this.s=before?JSON.parse(before):null;this._waiting=waitingBefore;return {ok:false,error:String(e.message||e)}}
 }
}
g.RiichiRoom=Room;if(typeof module!=='undefined')module.exports={Room,tiles,RULE,norm,yakuName};
})(globalThis);
