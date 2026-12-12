using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;

namespace VpnStar
{
    internal enum VpnState { Idle, Connecting, Connected, Error }

    /// <summary>Connection logic: failover, auto-reconnect, "authentication failed" retry window, kill switch.</summary>
    internal sealed class Controller
    {
        private const int AuthRetryWindowMs = 120000;   // an old session may linger on the server for ~2 minutes
        private const int AuthRetryDelayMs = 5000;

        public event Action StateChanged;

        // Smart protocol: servers of the DNS pool with a weak upload are skipped
        private const double MinUploadKBps = 60.0;       // below this upload speed (KB/s) a server is rejected
        private const int MaxSpeedRejects = 4;           // after this many rejected servers the current one is accepted
        private readonly HashSet<string> badIps = new HashSet<string>();
        private int speedRejects;

        // shown by the UI
        private const int SmartRounds = 2;            // failed rounds before the Smart protocol switches
        private const int SmartMaxMs = 75000;         // ... or this much time on one protocol
        public volatile string FlagIso = "";          // ISO country code of the server we are connected to
        public volatile int Notice;                   // 1 = the account has expired (login keeps failing)
        private long connectedTicks;                  // UTC ticks when the connection came up (0 = not connected)
        public DateTime? ConnectedAt
        {
            get { long t = Interlocked.Read(ref connectedTicks); return t == 0 ? (DateTime?)null : new DateTime(t, DateTimeKind.Utc); }
        }
        private volatile VpnState state = VpnState.Idle;
        private volatile bool stop;
        private Thread worker;
        private static readonly Random Rnd = new Random();

        public VpnState State { get { return state; } }
        public bool Busy { get { return state == VpnState.Connecting || state == VpnState.Connected; } }

        private void SetState(VpnState s)
        {
            state = s;
            Action h = StateChanged;
            if (h != null) h();
        }

        public void Start(Proto proto, string user, string pass, AppSettings settings)
        {
            if (worker != null && worker.IsAlive) return;
            stop = false;
            Notice = 0;
            SetState(VpnState.Connecting);
            AppSettings s = settings.Clone();
            worker = new Thread(delegate () { RunLoop(proto, user, pass, s); });
            worker.IsBackground = true;
            worker.Name = "vpnstar-connection";
            worker.Start();
        }

        public void Stop()
        {
            stop = true;
            Vpn.CancelDial();
        }

        public void StopAndWait(int ms)
        {
            Stop();
            Thread t = worker;
            if (t != null && t.IsAlive) t.Join(ms);
        }

        private void SleepOrStop(int ms)
        {
            int left = ms;
            while (left > 0 && !stop) { Thread.Sleep(Math.Min(left, 250)); left -= 250; }
        }

        private static IPAddress Resolve(string host)
        {
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip) && ip.AddressFamily == AddressFamily.InterNetwork) return ip;
            IPAddress[] v4 = Dns.GetHostAddresses(host).Where(delegate (IPAddress a) { return a.AddressFamily == AddressFamily.InterNetwork; }).ToArray();
            if (v4.Length == 0) throw new Exception("Cannot resolve " + host);
            return v4[Rnd.Next(v4.Length)];
        }

        private void MarkConnected(string host, AppSettings s, Proto active)
        {
            try
            {
                Interlocked.Exchange(ref connectedTicks, DateTime.UtcNow.Ticks);
                Log.D("Protocol in use: " + active.Label());
                string iso = (string.IsNullOrWhiteSpace(s.Server) && s.Country != Countries.Smart) ? Countries.IsoOf(s.Country) : "";
                FlagIso = iso;
                Action h = StateChanged;
                if (h != null) h();
                if (iso.Length == 0) LookupCountry();     // smart server: ask where the exit IP is
            }
            catch (Exception) { }
        }

        private void ClearConnected()
        {
            Interlocked.Exchange(ref connectedTicks, 0);
            FlagIso = "";
        }

        private static string FetchCode(string url, string key)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                req.UserAgent = "VPNSTAR";
                using (WebResponse resp = req.GetResponse())
                using (System.IO.StreamReader r = new System.IO.StreamReader(resp.GetResponseStream()))
                {
                    Match m = Regex.Match(r.ReadToEnd(), "\"" + key + "\"\\s*:\\s*\"([A-Za-z]{2})\"");
                    return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
                }
            }
            catch (Exception) { return null; }
        }

        /// <summary>Best effort: which country is the server in? The request goes through the tunnel.</summary>
        private void LookupCountry()
        {
            Thread t = new Thread(delegate ()
            {
                int waited = 0;
                while (state != VpnState.Connected && waited < 12000 && !stop) { Thread.Sleep(300); waited += 300; }
                if (state != VpnState.Connected) return;
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | (SecurityProtocolType)192; } catch (Exception) { }
                string code = FetchCode("https://ipwho.is/?fields=country_code", "country_code")
                           ?? FetchCode("https://api.country.is/", "country")
                           ?? FetchCode("http://ip-api.com/json/?fields=countryCode", "countryCode");
                if (code != null && state == VpnState.Connected)
                {
                    FlagIso = code;
                    Action h = StateChanged;
                    if (h != null) h();
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        /// <summary>Smart protocol: picks an IP of the DNS pool that has not been rejected yet.</summary>
        private IPAddress PickIp(string host)
        {
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip) && ip.AddressFamily == AddressFamily.InterNetwork) return ip;
            IPAddress fallback = null;
            for (int attempt = 0; attempt < 8 && !stop; attempt++)
            {
                IPAddress[] v4 = new IPAddress[0];
                try { v4 = Dns.GetHostAddresses(host).Where(delegate (IPAddress a) { return a.AddressFamily == AddressFamily.InterNetwork; }).ToArray(); }
                catch (Exception) { }
                List<IPAddress> fresh = v4.Where(delegate (IPAddress a) { return !badIps.Contains(a.ToString()); }).ToList();
                if (fresh.Count > 0) return fresh[Rnd.Next(fresh.Count)];
                if (v4.Length > 0) fallback = v4[Rnd.Next(v4.Length)];
                Thread.Sleep(300);
            }
            if (fallback != null) return fallback;
            throw new Exception("Cannot resolve " + host);
        }

        /// <summary>Upload speed through the tunnel in KB/s; -1 when the test could not run (then the server is not judged).</summary>
        private static double UploadKBps()
        {
            const string url = "https://speed.cloudflare.com/__up";
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | (SecurityProtocolType)192; } catch (Exception) { }
            try
            {
                // warm-up: opens the TLS connection so that only the upload itself is timed
                HttpWebRequest w = (HttpWebRequest)WebRequest.Create(url);
                w.Method = "POST";
                w.Proxy = null;
                w.Timeout = 6000;
                w.ContentLength = 1;
                w.UserAgent = "VPNSTAR";
                using (System.IO.Stream ws = w.GetRequestStream()) { ws.WriteByte(0); }
                using (WebResponse wr = w.GetResponse()) { }
            }
            catch (Exception) { return -1; }
            try
            {
                const int size = 262144;
                HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
                r.Method = "POST";
                r.Proxy = null;
                r.Timeout = 6000;
                r.ReadWriteTimeout = 5000;
                r.ContentLength = size;
                r.AllowWriteStreamBuffering = false;
                r.UserAgent = "VPNSTAR";
                Stopwatch sw = Stopwatch.StartNew();
                using (System.IO.Stream rs = r.GetRequestStream())
                {
                    byte[] buf = new byte[16384];
                    int sent = 0;
                    while (sent < size)
                    {
                        int n = Math.Min(buf.Length, size - sent);
                        rs.Write(buf, 0, n);
                        sent += n;
                        if (sw.ElapsedMilliseconds > 5000) return 0;
                    }
                }
                using (WebResponse rr = r.GetResponse()) { }
                sw.Stop();
                return size / 1024.0 / Math.Max(0.001, sw.Elapsed.TotalSeconds);
            }
            catch (WebException ex) { return ex.Status == WebExceptionStatus.ProtocolError ? -1 : 0; }
            catch (Exception) { return 0; }
        }

        private void RunLoop(Proto proto, string user, string pass, AppSettings s)
        {
            Log.Clear();
            badIps.Clear();
            speedRejects = 0;
            string[] hosts = Countries.Hosts(s);
            Log.D("Start: " + proto.Label() + ", servers: " + string.Join(" / ", hosts));

            string failed = "";
            if (!proto.Ready()) failed = proto.Label() + " is not available in this version yet";
            else if (string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(pass)) failed = "Enter username and password";

            DateTime authSince = DateTime.MinValue;
            int backoff = 2000;
            int quickDrops = 0;
            Proto smartProto = Proto.L2TP;                 // Smart protocol: L2TP first, SSTP after repeated failures
            int smartFails = 0;
            DateTime smartPhaseAt = DateTime.UtcNow;

            while (failed.Length == 0 && !stop)
            {
                bool connected = false, authFailed = false, roundRejected = false;
                DateTime upAt = DateTime.UtcNow;

                Proto active = proto == Proto.Smart ? smartProto : proto;
                // SSTP uses only the main domain; L2TP keeps using both (main, then backup) exactly as before
                string[] tryHosts = active == Proto.SSTP ? new string[] { hosts[0] } : hosts;
                for (int i = 0; i < tryHosts.Length && !stop; i++)
                {
                    string host = tryHosts[i];
                    Log.D("Connecting to " + host);
                    try
                    {
                        IPAddress ip = proto == Proto.Smart ? PickIp(host) : Resolve(host);
                        Log.D("Server " + host + " -> " + ip);
                        if (s.KillSwitch) KillSwitch.Apply(new IPAddress[] { ip });
                        if (active == Proto.SSTP)
                        {
                            // Windows validates the server certificate against the NAME, so it must dial the name.
                            // With the kill switch on, pin the name to the IP address that the firewall rules allow.
                            if (s.KillSwitch || proto == Proto.Smart) HostsPin.Pin(host, ip);
                            Vpn.CreateProfileSstp(host, s.SstpPort);
                        }
                        else if (active == Proto.PPTP)
                        {
                            Vpn.CreateProfilePptp(ip.ToString());
                        }
                        else
                        {
                            Vpn.CreateProfile(ip.ToString(), s.Psk);
                        }
                        string output;
                        int code = Vpn.Dial(user, pass, out output);
                        if (stop) break;
                        if (code == 0 && proto == Proto.Smart && speedRejects < MaxSpeedRejects)
                        {
                            // Smart protocol: a server with a weak upload is dropped and another one of the pool is tried
                            Log.D("Checking upload speed through " + ip + " ...");
                            double kbps = UploadKBps();
                            if (stop) break;
                            if (kbps >= 0 && kbps < MinUploadKBps)
                            {
                                badIps.Add(ip.ToString());
                                speedRejects++;
                                roundRejected = true;
                                Log.D("Upload speed to " + ip + " is too low (" + (int)kbps + " KB/s) - trying another server");
                                Vpn.Hangup();
                            }
                            else
                            {
                                Log.D(kbps >= 0 ? "Upload speed ok (" + (int)kbps + " KB/s)" : "Upload speed check skipped (test server not reachable)");
                            }
                        }
                        if (code == 0 && !roundRejected)
                        {
                            connected = true;
                            upAt = DateTime.UtcNow;
                            Vpn.ApplyNetwork(s.Mtu, s.Dns1, s.Dns2);
                            Log.D("Connected");
                            MarkConnected(host, s, active);
                            SetState(VpnState.Connected);
                            while (!stop && Vpn.IsUp()) Thread.Sleep(1000);
                            ClearConnected();
                            Log.D(stop ? "Disconnected" : "Connection ended");
                        }
                        else if (roundRejected)
                        {
                            // already handled above
                        }
                        else if (code == 691)
                        {
                            authFailed = true;
                            Log.D("Authentication failed (wrong username or password) [691]");
                        }
                        else
                        {
                            string hint = active == Proto.SSTP
                                ? " - SSTP: check that the server certificate is valid, trusted by Windows and issued for this name, and that TCP 443 is open"
                                : (active == Proto.PPTP
                                    ? " - PPTP: TCP 1723 and the GRE protocol (47) must be open on the server and not blocked by your router or ISP"
                                    : "");
                            Log.D("Error: " + Vpn.Explain(code, output) + hint);
                            Vpn.Hangup();
                        }
                    }
                    catch (Exception e)
                    {
                        Log.D("Error: " + e.Message);
                    }
                    if (connected || authFailed || roundRejected) break;      // the backup server is only for "cannot connect"
                    if (!stop && i < tryHosts.Length - 1) Log.D("Trying backup server");
                }

                if (proto == Proto.Smart && !stop)
                {
                    DateTime nowSmart = DateTime.UtcNow;
                    if (connected) { smartFails = 0; smartPhaseAt = nowSmart; }
                    else if (!authFailed && !roundRejected)
                    {
                        smartFails++;
                        if (smartFails >= SmartRounds || (nowSmart - smartPhaseAt).TotalMilliseconds >= SmartMaxMs)
                        {
                            smartProto = smartProto == Proto.L2TP ? Proto.SSTP : Proto.L2TP;
                            smartFails = 0;
                            smartPhaseAt = nowSmart;
                            Log.D("Smart protocol: switching to " + smartProto.Label());
                        }
                    }
                }

                if (stop) break;
                if (roundRejected) continue;         // weak upload: try another server of the pool right away
                if (!s.AutoReconnect) { if (!connected) failed = "Connection failed"; break; }

                if (connected)
                {
                    authSince = DateTime.MinValue;
                    backoff = 2000;
                    quickDrops = (DateTime.UtcNow - upAt).TotalMilliseconds < 8000 ? quickDrops + 1 : 0;
                    if (quickDrops >= 3)
                    {
                        failed = "The connection keeps dropping right after it is established. Please send the log to support.";
                        break;
                    }
                    Log.D("Reconnecting...");
                    SleepOrStop(2000 * (quickDrops + 1));
                }
                else if (authFailed)
                {
                    DateTime now = DateTime.UtcNow;
                    if (authSince == DateTime.MinValue) authSince = now;
                    double elapsed = (now - authSince).TotalMilliseconds;
                    if (elapsed >= AuthRetryWindowMs)
                    {
                        failed = "Authentication failed repeatedly for 2 minutes - stopped. Check username/password.";
                        Notice = 1;        // tells the user that the account has expired
                        break;
                    }
                    Log.D("Authentication failed - the old session may still be on the server; retrying (" +
                          (int)((AuthRetryWindowMs - elapsed) / 1000) + "s left)");
                    SleepOrStop(AuthRetryDelayMs);
                }
                else
                {
                    authSince = DateTime.MinValue;
                    Log.D("Retrying in " + (backoff / 1000) + "s");
                    SleepOrStop(backoff);
                    backoff = Math.Min(backoff * 2, 15000);
                }
                if (!stop) SetState(VpnState.Connecting);
            }

            Vpn.Hangup();
            KillSwitch.Remove();       // never leave the user without Internet once we have stopped
            HostsPin.Unpin();
            ClearConnected();
            if (failed.Length > 0) { Log.D("Stopped: " + failed); SetState(VpnState.Error); }
            else SetState(VpnState.Idle);
        }
    }
}
