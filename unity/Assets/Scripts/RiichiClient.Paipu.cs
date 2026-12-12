using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace YunJian.Riichi
{
    public partial class RiichiClient
    {
        const int MaxPaipuAttempts = 3;
        sealed class PaipuClaim { public int attempts; public bool complete; public float retryAt; }
        readonly Dictionary<int, PaipuClaim> paipuClaims = new Dictionary<int, PaipuClaim>();
        string paipuRoom, paipuToken;
        PaipuClaim paipuInFlight;

        bool CanClaimPaipu(RoomView view)
        {
            if (view == null || view.spectator || IsSpectating || IsReplaying || validationSession || CharacterRoster.PreviewOnly || PlayerRecord.PreviewOnly ||
                string.IsNullOrEmpty(view.audioRoom) || string.IsNullOrEmpty(token) || view.you < 0 || view.you >= view.players.Length ||
                view.players[view.you].bot) return false;
#if UNITY_EDITOR
            if (SessionPreviewOnly || ValidationCaptureRequests) return false;
#endif
            return true;
        }

        // Live session updates, including resume, are the only entry point. The replay
        // renderer can use PaipuStore.TryRead without activating a session.
        void ClaimFinishedPaipu(RoomView view)
        {
            if (!CanClaimPaipu(view)) return;
            if (paipuRoom != view.audioRoom || paipuToken != token)
            {
                paipuRoom = view.audioRoom;
                paipuToken = token;
                paipuClaims.Clear();
                paipuInFlight = null;
            }
            bool final = view.phase == "result" && view.result?.matchOver == true;
            var advertised = view.paipuMatches ?? Array.Empty<int>();
            var eligible = final ? advertised.Append(view.matchSeq).Distinct() : advertised.AsEnumerable();
            var matches = eligible.Where(seq => seq > 0).OrderByDescending(seq => seq).ToArray();
            foreach (int obsolete in paipuClaims.Keys.Except(matches).ToArray()) paipuClaims.Remove(obsolete);
            if (paipuInFlight != null || !ValidEndpoint(endpoint)) return;
            foreach (int seq in matches)
            {
                if (!paipuClaims.TryGetValue(seq, out var claim))
                {
                    claim = new PaipuClaim { complete = PaipuStore.Default.TryRead(view.audioRoom, seq, out _, out _) };
                    paipuClaims.Add(seq, claim);
                }
                if (claim.complete || claim.attempts >= MaxPaipuAttempts || Time.unscaledTime < claim.retryAt) continue;
                claim.attempts++;
                paipuInFlight = claim;
                var request = new PaipuRequest { roomId = view.audioRoom, matchSeq = seq, token = token };
                StartCoroutine(ReceivePaipu(request, endpoint, generation, view.you, claim));
                return;
            }
        }

        IEnumerator ReceivePaipu(PaipuRequest request, string address, int gen, int seat, PaipuClaim claim)
        {
            try
            {
                using (var web = new UnityWebRequest(address + "/api", "POST"))
                {
                    web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(request)));
                    web.downloadHandler = new DownloadHandlerBuffer();
                    web.SetRequestHeader("Content-Type", "application/json");
                    web.timeout = 13;
                    web.redirectLimit = 0;
                    ReviewCountReplayNetwork();
                    yield return web.SendWebRequest();
                    if (gen != generation || !CanClaimPaipu(State) || State.audioRoom != request.roomId ||
                        token != request.token || endpoint != address || State.you != seat) yield break;

                    claim.retryAt = Time.unscaledTime + 1.2f;
                    if (web.result != UnityWebRequest.Result.Success) yield break;
                    PaipuReply reply = null;
                    try { reply = JsonUtility.FromJson<PaipuReply>(web.downloadHandler.text); }
                    catch (ArgumentException) { }
                    if (reply?.ok != true)
                    {
                        claim.complete = reply?.code == "PAIPU_DENIED" || reply?.code == "PAIPU_GONE" || reply?.code == "PAIPU_UNAVAILABLE";
                        yield break;
                    }
                    if (reply.ownSeat != seat || string.IsNullOrEmpty(reply.paipuJson)) yield break;

                    int? pt = PlayerRecord.MatchPt(request.roomId, request.matchSeq);
                    ReviewCountReplayRecord();
                    claim.complete = PaipuStore.Default.TrySave(request.roomId, request.matchSeq, reply.paipuJson, seat, pt, out var error);
                    if (!claim.complete && claim.attempts >= MaxPaipuAttempts) Debug.LogWarning("牌谱保存失败：" + error);
                }
            }
            finally
            {
                if (paipuInFlight == claim) paipuInFlight = null;
            }
        }
    }
}
