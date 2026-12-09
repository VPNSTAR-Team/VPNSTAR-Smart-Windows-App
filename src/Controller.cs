using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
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

        private void RunLoop(Proto proto, string user, string pass, AppSettings s)
        {
            Log.Clear();
            string[] hosts = Countries.Hosts(s);
            Log.D("Start: " + proto.Label() + ", servers: " + string.Join(" / ", hosts));

            string failed = "";
            if (!proto.Ready()) failed = proto.Label() + " is not available in this version yet";
            else if (string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(pass)) failed = "Enter username and password";

            DateTime authSince = DateTime.MinValue;
            int backoff = 2000;
            int quickDrops = 0;

            while (failed.Length == 0 && !stop)
            {
                bool connected = false, authFailed = false;
                DateTime upAt = DateTime.UtcNow;

                for (int i = 0; i < hosts.Length && !stop; i++)
                {
                    string host = hosts[i];
                    Log.D("Connecting to " + host);
                    try
                    {
                        IPAddress ip = Resolve(host);
                        Log.D("Server " + host + " -> " + ip);
                        if (s.KillSwitch) KillSwitch.Apply(new IPAddress[] { ip });
                        if (proto == Proto.SSTP)
                        {
                            // Windows validates the server certificate against the NAME, so it must dial the name.
                            // With the kill switch on, pin the name to the IP address that the firewall rules allow.
                            if (s.KillSwitch) HostsPin.Pin(host, ip);
                            Vpn.CreateProfileSstp(host);
                        }
                        else
                        {
                            Vpn.CreateProfile(ip.ToString(), s.Psk);
                        }
                        string output;
                        int code = Vpn.Dial(user, pass, out output);
                        if (stop) break;
                        if (code == 0)
                        {
                            connected = true;
                            upAt = DateTime.UtcNow;
                            Vpn.ApplyNetwork(s.Mtu, s.Dns1, s.Dns2);
                            Log.D("Connected");
                            SetState(VpnState.Connected);
                            while (!stop && Vpn.IsUp()) Thread.Sleep(1000);
                            Log.D(stop ? "Disconnected" : "Connection ended");
                        }
                        else if (code == 691)
                        {
                            authFailed = true;
                            Log.D("Authentication failed (wrong username or password) [691]");
                        }
                        else
                        {
                            string hint = proto == Proto.SSTP
                                ? " - SSTP: check that the server certificate is valid, trusted by Windows and issued for this name, and that TCP 443 is open"
                                : "";
                            Log.D("Error: " + Vpn.Explain(code, output) + hint);
                            Vpn.Hangup();
                        }
                    }
                    catch (Exception e)
                    {
                        Log.D("Error: " + e.Message);
                    }
                    if (connected || authFailed) break;      // the backup server is only for "cannot connect"
                    if (!stop && i < hosts.Length - 1) Log.D("Trying backup server");
                }

                if (stop) break;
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
            if (failed.Length > 0) { Log.D("Stopped: " + failed); SetState(VpnState.Error); }
            else SetState(VpnState.Idle);
        }
    }
}
