// NavLink v1 unit-side client state machine (docs/20 sections 5-7).
// Transport-agnostic and deterministic: the host passes a monotonic millisecond
// clock, sends the returned requests itself and reports the outcome back.
using System;

namespace NavLink.Core
{
    public enum LinkState { Stopped, Connecting, Connected, Lost, Incompatible, NoService }

    public enum Freshness { None, Fresh, Aging, Expired }

    public sealed class ClientConfig
    {
        public int RequestTimeoutMs = 2500;
        public int LinkLostMs = 5000;
        public int StaleMs = 3000;       // data older than this: shown with a stale marker
        public int ExpiredMs = 10000;    // data older than this: guidance withdrawn
        public int MinPollMs = 500;      // lower bound applied to the phone's suggested poll
        public int MaxConsecutiveInvalid = 3;
        public int MaxConsecutiveOutOfOrder = 5;
        public int IncompatibleRetryMs = 30000;
        public int[] BackoffMs = new int[] { 1000, 2000, 3000 };
        public int ClientMinVersion = 1, ClientMaxVersion = 1;
    }

    public sealed class Request
    {
        public int Id;
        public bool IsHello;
        public string PathAndQuery;
    }

    public sealed class ClientCounters
    {
        public int Requests, Accepted, Duplicates, OutOfOrder, PayloadConflicts, Invalid,
            TransportErrors, Timeouts, SessionsStarted, SessionErrors, VersionErrors, Busy, LateResponses;
    }

    public sealed class ClientSnapshot
    {
        public LinkState Link;
        public StateMessage State;     // last accepted state, may be null
        public Freshness Freshness;
        public long DataAgeMs = -1;    // upper bound of the age of State, -1 if none
        public string Sid;
        public int PhoneMinVersion = -1, PhoneMaxVersion = -1; // after a VERSION error
        public string LastError = "";
    }

    public sealed class NavLinkClient
    {
        enum Phase { Stopped, Running, Incompatible }

        readonly ClientConfig cfg;
        Phase phase = Phase.Stopped;
        bool noService;

        // request cycle
        int nextId = 1;
        Request outstanding;
        long sentAt;
        long nextActionAt;
        int backoffIndex;

        // session
        string sid;
        int version;
        int pollMs;
        int lastSeq;
        int consecutiveInvalid, consecutiveOutOfOrder;

        // link and data
        bool everGood;
        long lastGoodAt;
        StateMessage current;
        long currentSourceLb;   // lower bound of the source time in local ms
        int phoneMin = -1, phoneMax = -1;
        string lastError = "";

        public readonly ClientCounters Counters = new ClientCounters();

        public NavLinkClient(ClientConfig config) { cfg = config != null ? config : new ClientConfig(); }

        public string SessionId { get { return sid; } }
        public int PollIntervalMs { get { return pollMs; } }

        public void Start(long now)
        {
            phase = Phase.Running;
            nextActionAt = now;
        }

        public void Stop()
        {
            phase = Phase.Stopped;
            outstanding = null;
        }

        /// <summary>Advance time. Returns the request to send now, or null.</summary>
        public Request Tick(long now)
        {
            if (phase == Phase.Stopped) return null;
            if (outstanding != null)
            {
                if (now - sentAt < cfg.RequestTimeoutMs) return null;
                outstanding = null;
                Counters.Timeouts++;
                Failure(now, "timeout");
            }
            if (now < nextActionAt) return null;

            Request r = new Request();
            r.Id = nextId++;
            if (sid == null || phase == Phase.Incompatible)
            {
                r.IsHello = true;
                r.PathAndQuery = "/navlink/hello?min=" + cfg.ClientMinVersion + "&max=" + cfg.ClientMaxVersion;
            }
            else
            {
                r.PathAndQuery = "/navlink/state?v=" + version + "&sid=" + sid;
            }
            outstanding = r;
            sentAt = now;
            Counters.Requests++;
            return r;
        }

        /// <summary>Report an HTTP response (any status) for a request from Tick.</summary>
        public void OnResponse(int requestId, long now, int httpStatus, byte[] body)
        {
            if (outstanding == null || outstanding.Id != requestId) { Counters.LateResponses++; return; }
            Request req = outstanding;
            long reqSentAt = sentAt;
            long rtt = now - sentAt;
            outstanding = null;

            ParseResult p = (body != null && body.Length > 0) ? Protocol.Parse(body) : null;

            if (httpStatus == 200)
            {
                if (p == null || !p.Ok) { Invalid(now, p == null ? "empty 200 body" : p.Error + ": " + p.Detail); return; }
                if (p.Type == MessageType.Error) { HandleError(now, p.Err.Code, p.Err); return; }
                if (req.IsHello && p.Type == MessageType.Hello) { HandleHello(now, p.Hello); return; }
                if (!req.IsHello && p.Type == MessageType.State) { HandleState(now, reqSentAt, rtt, p.State); return; }
                Invalid(now, "unexpected message type " + p.Type);
                return;
            }

            string code;
            ErrorMessage em = null;
            if (p != null && p.Ok && p.Type == MessageType.Error) { em = p.Err; code = em.Code; }
            else if (httpStatus == 410) code = ErrorCodes.Session;
            else if (httpStatus == 426) code = ErrorCodes.Version;
            else if (httpStatus == 400) code = ErrorCodes.BadRequest;
            else if (httpStatus == 503) code = ErrorCodes.Busy;
            else if (httpStatus == 404) { NoService(now); return; }
            else code = ErrorCodes.Internal;
            HandleError(now, code, em);
        }

        /// <summary>Report a transport failure (connection refused, reset, PCF down...).</summary>
        public void OnTransportError(int requestId, long now, string reason)
        {
            if (outstanding == null || outstanding.Id != requestId) { Counters.LateResponses++; return; }
            outstanding = null;
            Counters.TransportErrors++;
            Failure(now, "transport: " + reason);
        }

        /// <summary>Host notification that the phone link went down (e.g. PcfChanged).</summary>
        public void OnLinkDown(long now)
        {
            if (outstanding != null) { outstanding = null; Counters.TransportErrors++; }
            Failure(now, "link down");
        }

        public ClientSnapshot Snapshot(long now)
        {
            ClientSnapshot s = new ClientSnapshot();
            if (phase == Phase.Stopped) s.Link = LinkState.Stopped;
            else if (phase == Phase.Incompatible) s.Link = noService ? LinkState.NoService : LinkState.Incompatible;
            else if (everGood && now - lastGoodAt <= cfg.LinkLostMs) s.Link = LinkState.Connected;
            else if (everGood) s.Link = LinkState.Lost;
            else s.Link = LinkState.Connecting;
            s.Sid = sid;
            s.PhoneMinVersion = phoneMin;
            s.PhoneMaxVersion = phoneMax;
            s.LastError = lastError;
            s.State = current;
            if (current == null) { s.Freshness = Freshness.None; return s; }
            s.DataAgeMs = now - currentSourceLb;
            if (s.DataAgeMs < 0) s.DataAgeMs = 0;
            if (s.DataAgeMs > cfg.ExpiredMs) s.Freshness = Freshness.Expired;
            else if (s.DataAgeMs > cfg.StaleMs) s.Freshness = Freshness.Aging;
            else s.Freshness = Freshness.Fresh;
            return s;
        }

        // ---- internals ----

        void Good(long now)
        {
            everGood = true;
            lastGoodAt = now;
            backoffIndex = 0;
        }

        void HandleHello(long now, HelloMessage h)
        {
            if (h.Version < cfg.ClientMinVersion || h.Version > cfg.ClientMaxVersion)
            {
                phoneMin = h.Version; phoneMax = h.Version;
                Incompatible(now, "phone chose unsupported version " + h.Version);
                return;
            }
            Good(now);
            sid = h.Sid;
            version = h.Version;
            pollMs = Math.Max(h.PollMs, cfg.MinPollMs);
            lastSeq = 0;
            consecutiveInvalid = 0;
            consecutiveOutOfOrder = 0;
            noService = false;
            phase = Phase.Running;
            Counters.SessionsStarted++;
            nextActionAt = now; // first state immediately
        }

        void HandleState(long now, long reqSentAt, long rtt, StateMessage m)
        {
            if (m.Sid != sid || m.Version != version) { Invalid(now, "state for another session/version"); return; }
            Good(now);
            consecutiveInvalid = 0;
            long lb = now - rtt - m.AgeMs;
            if (lastSeq == 0 || m.Seq > lastSeq)
            {
                current = m;
                currentSourceLb = lb;
                lastSeq = m.Seq;
                consecutiveOutOfOrder = 0;
                Counters.Accepted++;
            }
            else if (m.Seq == lastSeq)
            {
                consecutiveOutOfOrder = 0;
                // A repeated seq carries no new information. Its age is deliberately NOT used to
                // tighten the freshness bound: a replayed or cached copy would otherwise make
                // old data look fresh indefinitely (docs/20 section 6.3).
                Counters.Duplicates++;
                if (!m.SamePayload(current)) Counters.PayloadConflicts++;
            }
            else
            {
                Counters.OutOfOrder++;
                consecutiveOutOfOrder++;
                if (consecutiveOutOfOrder >= cfg.MaxConsecutiveOutOfOrder)
                {
                    lastError = "sequence went backwards repeatedly; re-handshake";
                    sid = null;
                    consecutiveOutOfOrder = 0;
                    nextActionAt = now;
                    return;
                }
            }
            long next = reqSentAt + pollMs;
            nextActionAt = next > now ? next : now;
        }

        void HandleError(long now, string code, ErrorMessage em)
        {
            lastError = "error " + code + (em != null && em.Text.Length > 0 ? ": " + em.Text : "");
            if (code == ErrorCodes.Session)
            {
                Counters.SessionErrors++;
                Good(now);           // the phone answered: link is alive
                sid = null;
                nextActionAt = now;  // re-handshake at once
            }
            else if (code == ErrorCodes.Version)
            {
                Counters.VersionErrors++;
                if (em != null) { phoneMin = em.MinVersion; phoneMax = em.MaxVersion; }
                Incompatible(now, lastError);
            }
            else if (code == ErrorCodes.Busy)
            {
                Counters.Busy++;
                Good(now);
                int wait = (em != null && em.RetryMs >= 0) ? em.RetryMs : cfg.BackoffMs[0];
                nextActionAt = now + Math.Max(wait, cfg.MinPollMs);
            }
            else if (code == ErrorCodes.BadRequest)
            {
                sid = null;          // our request was not understood: start over
                Failure(now, lastError);
            }
            else
            {
                Failure(now, lastError);
            }
        }

        void Invalid(long now, string why)
        {
            Counters.Invalid++;
            lastError = "invalid message: " + why;
            consecutiveInvalid++;
            if (consecutiveInvalid >= cfg.MaxConsecutiveInvalid)
            {
                consecutiveInvalid = 0;
                sid = null;
                Failure(now, lastError);
                return;
            }
            nextActionAt = now + (pollMs > 0 ? pollMs : cfg.BackoffMs[0]);
        }

        void Failure(long now, string why)
        {
            lastError = why;
            if (phase == Phase.Incompatible) { nextActionAt = now + cfg.IncompatibleRetryMs; return; }
            int i = backoffIndex < cfg.BackoffMs.Length ? backoffIndex : cfg.BackoffMs.Length - 1;
            nextActionAt = now + cfg.BackoffMs[i];
            if (backoffIndex < cfg.BackoffMs.Length - 1) backoffIndex++;
        }

        void Incompatible(long now, string why)
        {
            lastError = why;
            sid = null;
            noService = false;
            phase = Phase.Incompatible;
            nextActionAt = now + cfg.IncompatibleRetryMs;
        }

        void NoService(long now)
        {
            Incompatible(now, "no NavLink service on the phone (HTTP 404)");
            noService = true;
        }
    }
}
