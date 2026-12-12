using System;

namespace YunJian.Riichi
{
    // This DTO contains only Room.view() public state, never the host snapshot.
    [Serializable] public class RoomReply {
        public bool ok, networkError; public string error, token, code; public RoomView state;
        public string spectatorToken; public long seq, retryAfterMs; public bool unchanged;
        public PublicOpponentCard publicCard;
        public static RoomReply Parse(string json){var reply=UnityEngine.JsonUtility.FromJson<RoomReply>(json);reply?.state?.Normalize();return reply;}
    }
    [Serializable] public sealed class PaipuRequest
    {
        public string op = "paipu", token, roomId;
        public int matchSeq;
    }
    [Serializable] public sealed class PaipuReply
    {
        public bool ok;
        public string code, error, paipuJson;
        public int ownSeat;
    }
    [Serializable] public class RoomView
    {
        public string phase, pin, recovery, drawn, audioRoom, roomId;
        public int handSeq,matchSeq,spectate; public long dealtAt,matchStartedAt,createdAt;
        public int[] paipuMatches = Array.Empty<int>();
        // Only this viewer's initial deal order; never part of PlayerView.
        public string[] openingHand = new string[0];
        public int aiLevel;
        public int version, you, n, rounds, round, dealer, honba, sticks, turn, remaining, audioSeq, yakumanIndicator, idleSeconds;
        public bool host, furiten, spectator;
        [NonSerialized] public bool replay;
        public LobbyRoomView lobby;
        public int resourceProtocol;public ResourceSetupView resourceSetup;public ResourcePeer[] resourcePeers=new ResourcePeer[0];
        public PlayerView[] players = new PlayerView[0];
        public string[] hand = new string[0], indicators = new string[0], waits = new string[0], log = new string[0];
        public Choice[] options = new Choice[0];
        public WaitDetail[] waitDetails = new WaitDetail[0];
        public DiscardHint[] discardHints = new DiscardHint[0];
        public PublicSound[] audioEvents = new PublicSound[0];
        public int emoteSeq,emoteCooldownMs;public PublicEmote[] emotes=new PublicEmote[0];
        public PendingView pending;
        public LastDiscard last;
        public ResultView result;
        internal RoomView WithPublicPerspective(int seat)
        {
            var view = (RoomView)MemberwiseClone();
            view.you = seat;
            view.hand = view.openingHand = view.waits = Array.Empty<string>();
            view.drawn = null;
            view.options = Array.Empty<Choice>();
            view.waitDetails = Array.Empty<WaitDetail>();
            view.discardHints = Array.Empty<DiscardHint>();
            view.furiten = false;
            view.yakumanIndicator = 0;
            return view;
        }
        // JsonUtility can materialize a JSON null inline class as a zero-value
        // object. A real preparation always has a positive server revision.
        public void Normalize(){if(resourceSetup!=null&&resourceSetup.revision<=0)resourceSetup=null;}
    }
    [Serializable] public class LobbyRoomView { public string category; public bool red, managed; }
    [Serializable] public sealed class RoomListing
    {
        public string roomId, pin, category, phase;
        public int n, rounds, spectate, matchSeq;
        public long createdAt, startedAt;
        public RoomListingSeat[] players;
        [NonSerialized] public string endpoint;
        public bool Preparing => phase == "lobby";
    }
    [Serializable] public sealed class RoomListingSeat
    {
        public int seat, skin, rank3, rank4;
        public string name, character, titleId;
        public bool bot;
    }
    [Serializable] public class PlayerView
    {
        public WardrobeLoadout wardrobe;
        public string name, avatar, autoReason, character;
        public int skin,aiLevel;
        // Humans publish a local profile. Bot ranks are derived from aiLevel.
        public PlayerRankProfile profile;
        public bool bot, auto, ready, online, takeoverMask;
        public int score, wind, riichi, riichiOrder, nuki, count;
        public string[] melds = new string[0];
        public RiverTile[] river = new RiverTile[0];
    }
    [Serializable] public class RiverTile { public string tile; public bool riichi, called, tsumogiri; }
    [Serializable] public class LastDiscard { public int from; public string tile; }
    [Serializable] public class PendingView { public int from; public string tile, kind; public bool riichi; public int[] waiting; }
    [Serializable] public class WaitDetail { public string tile; public bool ron, tsumo; public int remaining, yakumanRon, yakumanTsumo, ronHan, tsumoHan; }
    [Serializable] public class DiscardHint { public string id; public bool furiten; public WaitDetail[] waits = new WaitDetail[0]; }
    [Serializable] public class DrawDetail { public int seat; public bool tenpai; public string[] tiles = new string[0], waits = new string[0]; }
    [Serializable] public class Choice { public string id, kind, tile, meld; }
    // 'riichi' marks the declaration discard so the client plays the sideways clip.
    [Serializable] public class PublicSound { public int id, seat, nuki, from, riverIndex, meldIndex; public string kind, tile, winSource, meld, meldKind; public bool riichi; public long at; }
    [Serializable] public class PublicEmote {public int id,seat,emoji,skin,ageMs;public string character;public long at;}
    [Serializable] public class ResultView { public string title; public int[] delta; public bool matchOver, repeat; public WinDetail[] details; public bool draw, abort; public DrawDetail abortHand; public DrawDetail[] drawDetails = new DrawDetail[0];
        // Present only on the terminal result of a match.
        public StandingView[] standings = new StandingView[0]; public ResultRules rules;
        public PublicOpponentCard[] recentOpponents; public long recentOpponentsAt;
        public bool[] tenpai; public string[] revealed; public int[] nagashi; }
    [Serializable] public class PlayerRankProfile { public bool set; public int rank4, rank3; public string title,titleId; }
    [Serializable] public class ResultRules { public int n, rounds, start, initialDealer; public string category; }
    [Serializable] public class StandingView { public int seat, place, score; public bool bot; public SeatStats stats; }
    [Serializable] public class SeatStats { public int hands, wins, tsumo, dealIns, riichi, calls, winTurns, winPoints, ura; public BestHand best; public string highest; public HighlightCounts highlights; public TitleCounter[] titleFacts; }
    [Serializable] public class HighlightCounts { public int yakuman, kazoe, sanbaiman, baiman, nagashi, doubleRiichi; }
    // A JSON null deserializes as an empty instance; an empty winning tile means none.
    [Serializable] public class BestHand { public string[] tiles = new string[0], melds = new string[0]; public string tile, limit; public bool ron; public YakuDetail[] yaku = new YakuDetail[0]; public int fanshu, fu, damanguan, defen;
        public bool Exists => !string.IsNullOrEmpty(tile); }
    [Serializable] public class WinDetail { public int seat, from; public string name, hand, tile, winSource; public bool ron; public ScoreDetail score; public int nuki; public string limit; public string[] tiles, melds, ura; public YakuDetail[] yaku; }
    [Serializable] public class YakuDetail { public string name; public int han, yakuman; }
    // Normalized presentation yaku never contain mixed numeric/string fields.
    [Serializable] public class ScoreDetail { public int fu, fanshu, defen, damanguan;public int[] delta; }
    [Serializable] public class RequestBody
    {
        public WardrobeLoadout wardrobe;
        public PlayerRankProfile profile;
        [NonSerialized] public PublicOpponentCard publicCard;
        public string recentOpponentsAck;
        public string op, token, host, name, pin, recovery, action, id, category, room;
        public string roomId;
        public int spectate;
        public bool requireLobby;
        public string character; public int skin;public bool randomCharacters;public CharacterChoice[] characterPool;
        public int emoji;public bool randomBotAppearance;public CharacterChoice[] botCharacters;
        public bool randomBotWardrobe;public WardrobeChoices[] botWardrobes;
        public int resourceProtocol=1,setupRevision,resourceProgress;public string resourceStatus;public string[] fallbackCharacters,fallbackWardrobes;public ResourceShareRequest resourceShare;
        public int version, n, rounds, seat, handSeq;
        public int idleSeconds=120,aiLevel=1;
        public bool red = true, bots, fillBots, lobbyFlow, ready, enabled, userActive, present=true;

        public string ToWireJson() {
            string json = UnityEngine.JsonUtility.ToJson(this);
            // Unity's inline serialization can emit an empty object for a null class.
            // Include the card property only for requests that publish it.
            return publicCard == null ? json : json.Substring(0, json.Length - 1) +
                ",\"publicCard\":" + UnityEngine.JsonUtility.ToJson(publicCard) + "}";
        }
    }
    [Serializable] public sealed class SpectatorRequest
    {
        public string op, roomId, pin, spectatorToken, token;
        public int matchSeq, seat;
        public long sinceSeq, seq;
        public bool wantWaits;
    }
    [Serializable] public class HostConfig { public string host, error; public string[] addresses; public bool ready; }
    [Serializable] public class ResourcePeer {public string name,address,ticket;public int port,seat;public string[] hashes=new string[0];}
    [Serializable] public class ResourcePeerState {public int seat,progress;public string state;public string[] fallbackCharacters,fallbackWardrobes;}
    // Downloaded wardrobe ids of one category, offered to the host for AI outfits.
    [Serializable] public class WardrobeChoices {public string category;public string[] ids;}
    [Serializable] public class ResourceSetupView {public int revision;public long createdAt;public bool ready;public CharacterChoice[] choices;public WardrobeLoadout[] wardrobes;public ResourcePeerState[] players;}
    [Serializable] public class ResourceShareRequest {public int port;public string ticket;public string[] hashes;}
}
