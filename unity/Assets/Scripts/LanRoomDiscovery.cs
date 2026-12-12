using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace YunJian.Riichi
{
    // Only the explicit public listing and the legacy PIN response travel by UDP.
    public sealed class LanRoomDiscovery : IDisposable
    {
        const int Port=8766;
        const string Prefix="YUNJIAN-ROOM/1 ";
        const string ListPrefix="YUNJIAN-LIST/1 ";
        const int ListLimit=1200, NonceLength=16, ScanInterval=2000, ListingLifetime=6000;
        static readonly Regex RoomIdPattern=new Regex("^[0-9a-f]{16}$");
        static readonly Regex PinPattern=new Regex("^[0-9]{6}$");
        volatile string published="";
        volatile byte[] publishedListing;
        RoomView publishedView;
        int listRefresh;
        volatile bool stopped;
        UdpClient listener;
        public void Publish(RoomView view)
        {
#if !UNITY_ANDROID || UNITY_EDITOR
            if(ReferenceEquals(view,publishedView))return;
            publishedView=view;
            published=view!=null&&view.host&&view.phase!="empty"&&view.phase!="join"?view.pin??"": "";
            if(published.Length!=6||view.createdAt<=0||!RoomIdPattern.IsMatch(view.audioRoom??"")||
               (view.phase!="lobby"&&(view.spectate==-1||view.result?.matchOver==true))){
                publishedListing=null;return;
            }
            var listing=new RoomListing{
                roomId=view.audioRoom,pin=published,n=view.n,rounds=view.rounds,
                category=view.lobby?.category??"friend",phase=view.phase=="lobby"?"lobby":"playing",
                matchSeq=view.matchSeq,createdAt=view.createdAt,startedAt=view.matchStartedAt,spectate=view.spectate,
                players=view.players.Select((p,i)=>new RoomListingSeat{
                    seat=i,name=p.name,bot=p.bot,character=p.character,skin=p.skin,
                    titleId=p.profile?.titleId??"traveler",rank3=RankRules.Level(p,3),rank4=RankRules.Level(p,4)
                }).ToArray()
            };
            byte[] bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(listing));
            publishedListing=bytes.Length+ListPrefix.Length+NonceLength+1<=ListLimit?bytes:null;
#endif
        }
        public void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // The foreground RoomService answers even when Unity is paused.
            // Only one listener owns UDP 8766 on each phone.
            return;
#else
            try {
                listener=new UdpClient(new IPEndPoint(IPAddress.Any,Port));
                listener.Client.ReceiveTimeout=400;
                Task.Run(()=>{
                    var clock=Stopwatch.StartNew();
                    var replies=new Dictionary<IPAddress,long>();
                    long burstStart=0;int burstCount=0;
                    while(!stopped)try {
                        var peer=new IPEndPoint(IPAddress.Any,0);var packet=listener.Receive(ref peer);
                        if(packet.Length>64||!Endpoint(peer,out _))continue;
                        string query=Encoding.UTF8.GetString(packet);
                        if(query.Length==ListPrefix.Length+NonceLength&&query.StartsWith(ListPrefix,StringComparison.Ordinal)&&
                           RoomIdPattern.IsMatch(query.Substring(ListPrefix.Length))){
                            var listing=publishedListing;
                            if(listing==null)continue;
                            long now=clock.ElapsedMilliseconds;
                            if(now-burstStart>=1000){burstStart=now;burstCount=0;}
                            if(burstCount>=64||replies.TryGetValue(peer.Address,out long last)&&now-last<350)continue;
                            if(replies.Count>=128)replies.Remove(replies.Keys.First());
                            replies[peer.Address]=now;burstCount++;
                            byte[] header=Encoding.ASCII.GetBytes(query+" ");
                            var answer=new byte[header.Length+listing.Length];
                            Buffer.BlockCopy(header,0,answer,0,header.Length);
                            Buffer.BlockCopy(listing,0,answer,header.Length,listing.Length);
                            listener.Send(answer,answer.Length,peer);
                            continue;
                        }
                        string pin=published;
                        if(pin.Length!=6||query!=Prefix+pin)continue;
                        var reply=Encoding.UTF8.GetBytes(Prefix+pin+" OK");listener.Send(reply,reply.Length,peer);
                    }catch(SocketException){}catch(ObjectDisposedException){break;}
                });
            }catch(SocketException){listener?.Close();listener=null;}
#endif
        }
        public async Task<string> Find(string pin,CancellationToken cancel)
        {
            if(pin.Length!=6)return null;
            var targets=BroadcastTargets();
            return await Task.Run(()=>{
                using(var socket=new UdpClient(0)){
                    socket.EnableBroadcast=true;socket.Client.ReceiveTimeout=160;
                    var query=Encoding.UTF8.GetBytes(Prefix+pin);var clock=Stopwatch.StartNew();long next=0;
                    while(clock.ElapsedMilliseconds<4000&&!cancel.IsCancellationRequested){
                        if(clock.ElapsedMilliseconds>=next){next=clock.ElapsedMilliseconds+450;Broadcast(socket,query,targets);}
                        try {
                            var peer=new IPEndPoint(IPAddress.Any,0);var bytes=socket.Receive(ref peer);
                            if(bytes.Length>64||Encoding.UTF8.GetString(bytes)!=Prefix+pin+" OK")continue;
                            if(Endpoint(peer,out string endpoint))return endpoint;
                        }catch(SocketException){}
                    }
                    return null;
                }
            },cancel);
        }
        public void RefreshList()=>Interlocked.Exchange(ref listRefresh,1);

        public Task ScanList(Action<RoomListing[]> publish,CancellationToken cancel)
        {
            var context=SynchronizationContext.Current??throw new InvalidOperationException("Room list requires Unity's main thread");
            return Task.Run(()=>{
                using(var socket=new UdpClient(0)){
                    socket.EnableBroadcast=true;socket.Client.ReceiveTimeout=160;
                    var clock=Stopwatch.StartNew();
                    var rooms=new Dictionary<string,(RoomListing room,long seen)>();
                    long next=0;string header="";
                    while(!cancel.IsCancellationRequested&&!stopped){
                        long now=clock.ElapsedMilliseconds;
                        bool changed=false;
                        if(now>=next||Interlocked.Exchange(ref listRefresh,0)!=0){
                            Interlocked.Exchange(ref listRefresh,0);
                            next=now+ScanInterval;
                            string query=ListPrefix+Guid.NewGuid().ToString("N").Substring(0,NonceLength);
                            header=query+" ";
                            Broadcast(socket,Encoding.ASCII.GetBytes(query),BroadcastTargets());
                        }
                        try{
                            var peer=new IPEndPoint(IPAddress.Any,0);var bytes=socket.Receive(ref peer);
                            if(bytes.Length<=ListLimit&&peer.Port==Port&&Endpoint(peer,out string endpoint)){
                                string response=Encoding.UTF8.GetString(bytes);
                                if(response.StartsWith(header,StringComparison.Ordinal)&&TryListing(response.Substring(header.Length),out var room)){
                                    room.endpoint=endpoint;
                                    if(rooms.ContainsKey(room.roomId)||rooms.Count<256){
                                        rooms[room.roomId]=(room,clock.ElapsedMilliseconds);changed=true;
                                    }
                                }
                            }
                        }catch(SocketException){}
                        now=clock.ElapsedMilliseconds;
                        foreach(var expired in rooms.Where(item=>now-item.Value.seen>=ListingLifetime).Select(item=>item.Key).ToArray()){
                            rooms.Remove(expired);changed=true;
                        }
                        if(changed){
                            var list=rooms.Values.Select(x=>x.room).OrderByDescending(x=>x.createdAt).ThenBy(x=>x.roomId).ToArray();
                            context.Post(_=>{if(!cancel.IsCancellationRequested)publish(list);},null);
                        }
                    }
                }
            },cancel);
        }
        static bool TryListing(string json,out RoomListing room)
        {
            room=null;
            try{room=JsonUtility.FromJson<RoomListing>(json);}
            catch(ArgumentException){return false;}
            int seats=room?.n??0;
            return room!=null&&RoomIdPattern.IsMatch(room.roomId??"")&&PinPattern.IsMatch(room.pin??"")&&
                (room.n==3||room.n==4)&&(room.rounds==1||room.rounds==2||room.rounds==4)&&
                (room.category=="friend"||room.category=="ranked"||room.category=="competition")&&
                ((room.Preparing&&room.matchSeq==0)||(room.phase=="playing"&&room.matchSeq>0&&room.spectate!=-1))&&
                (room.spectate==0||room.spectate==120||room.spectate==300||room.spectate==-1)&&
                room.players!=null&&room.players.Length>0&&room.players.Length<=seats&&room.players.All(p=>p!=null&&p.seat>=0&&p.seat<seats&&p.name!=null)&&
                room.players.Select(p=>p.seat).Distinct().Count()==room.players.Length;
        }
        static bool Endpoint(IPEndPoint peer,out string endpoint)
        {
            endpoint="http://"+peer.Address+":8765";
            return peer.Address.AddressFamily==AddressFamily.InterNetwork&&RiichiClient.ValidEndpoint(endpoint);
        }
        static void Broadcast(UdpClient socket,byte[] bytes,HashSet<string> targets)
        {
            foreach(var target in targets)try{socket.Send(bytes,bytes.Length,new IPEndPoint(IPAddress.Parse(target),Port));}
            catch(SocketException){}
        }
        static HashSet<string> BroadcastTargets()
        {
            var targets=new HashSet<string>{"255.255.255.255","127.0.0.1"};
            try { foreach(var nic in NetworkInterface.GetAllNetworkInterfaces())foreach(var u in nic.GetIPProperties().UnicastAddresses) {
                if(u.Address.AddressFamily!=AddressFamily.InterNetwork||u.IPv4Mask==null)continue;
                var ip=u.Address.GetAddressBytes();var mask=u.IPv4Mask.GetAddressBytes();var b=new byte[4];
                for(int i=0;i<4;i++)b[i]=(byte)(ip[i]|~mask[i]);targets.Add(new IPAddress(b).ToString());
            }}catch(NetworkInformationException){}
            return targets;
        }
        public void Dispose(){stopped=true;published="";listener?.Close();}
    }
}
