using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace KopukGaraj
{
    /// Ortak oyundaki bir çalışan: kurucu (dükkân sahibi) ya da katılan arkadaş.
    public class NetPlayer
    {
        public ulong id;
        public string name;
        public int skin, glove, outfit;
        public OrtakOyuncu avatar;
    }

    /// Ortak dükkân: bağlantı katmanı (Netcode for GameObjects + Unity Transport).
    /// Kurucu dükkânı işletir (müşteri, para, saat, kayıt onun bilgisayarında); katılanlar onun dükkânına bağlanır,
    /// yaptıkları işi ve isteklerini kurucuya gönderir. Tüm iletiler tek bir adlandırılmış kanaldan bayt dizisi olarak gider.
    public static class Net
    {
        public const ushort Port = 7777;
        public const int Version = 1, MaxPlayers = 4;
        public const ulong HostId = NetworkManager.ServerClientId;
        const string Channel = "KG";

        static NetworkManager nm;
        static UnityTransport utp;

        /// Ağ açık (kurucu ya da bağlı/bağlanan katılımcı)
        public static bool Active => nm && nm.IsListening && !nm.ShutdownInProgress;
        public static bool IsHost => Active && nm.IsServer;
        public static bool IsClient => Active && !nm.IsServer;
        /// Katılımcı bağlandı ve dükkânın durumunu aldı
        public static bool Joined => IsClient && NetSync.Welcomed;
        public static ulong LocalId => nm ? nm.LocalClientId : HostId;
        public static readonly Dictionary<ulong, NetPlayer> Players = new Dictionary<ulong, NetPlayer>();
        public static NetPlayer Local => Players.TryGetValue(LocalId, out var p) ? p : null;
        /// Bağlantı koptuğunda ya da kurulamadığında menüde gösterilecek açıklama (sahne yeniden yüklense de kalır)
        public static string LastError;
        static readonly Dictionary<ulong, NetPlayer> approved = new Dictionary<ulong, NetPlayer>();
        /// İnternetten kurulduysa arkadaşların yazacağı davet kodu (Unity Relay); aynı ağdan kurulduysa boş
        public static string JoinCode { get; private set; }
        /// Davet kodu alınıyor ya da kodla bağlanılıyor (birkaç saniye sürer)
        public static bool Busy { get; private set; }
        /// Unity hizmetlerinde ayrı kimlik (aynı bilgisayarda iki pencereyle test için)
        public static string Profile;
        static int attempt;

        // ---------- kurma ve katılma ----------
        static void Create()
        {
            Kill();
            var go = new GameObject("OrtakOyunAgi");
            go.SetActive(false);
            utp = go.AddComponent<UnityTransport>();
            nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                ForceSamePrefabs = false,
            };
            nm.LogLevel = LogLevel.Error;
            utp.ConnectTimeoutMS = 1000; utp.MaxConnectAttempts = 10;
            utp.DisconnectTimeoutMS = 20000;
            go.SetActive(true);
            go.AddComponent<NetSync>();
            nm.ConnectionApprovalCallback = Approve;
            nm.OnClientConnectedCallback += OnConnected;
            nm.OnClientDisconnectCallback += OnDisconnected;
        }

        static void Register()
        {
            nm.CustomMessagingManager.RegisterNamedMessageHandler(Channel, (sender, reader) =>
            {
                reader.ReadValueSafe(out int len);
                var buf = new byte[len];
                reader.ReadBytesSafe(ref buf, len);
                if (NetSync.I) NetSync.I.Receive(sender, buf);
            });
        }

        static byte[] Hello(string name, int skin, int glove, int outfit)
        {
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(Version); w.Write(name ?? ""); w.Write(skin); w.Write(glove); w.Write(outfit);
            return ms.ToArray();
        }

        /// Bu bilgisayarda ortak oyunu açar: arkadaşlar bu bilgisayarın adresine bağlanır.
        /// listen: "0.0.0.0" ağdaki herkese açık; testte "127.0.0.1" yalnızca bu bilgisayar.
        public static bool Host(string listen = "0.0.0.0", ushort port = Port)
        {
            LastError = null;
            Create();
            utp.SetConnectionData("127.0.0.1", port, listen);
            if (!StartHost($"Ortak oyun açılamadı. {port} numaralı kapı başka bir program tarafından kullanılıyor olabilir.")) return false;
            Debug.Log($"[AG] Ortak oyun açıldı: {string.Join(", ", LocalAddresses())} · kapı {port}");
            return true;
        }

        static bool StartHost(string failMsg)
        {
            var s = GameManager.I.save;
            nm.NetworkConfig.ConnectionData = Hello(s.playerName, s.skin, s.glove, s.outfit);
            if (!nm.StartHost()) { LastError = failMsg; Kill(); return false; }
            Register();
            Players.Clear(); approved.Clear();
            Players[nm.LocalClientId] = new NetPlayer { id = nm.LocalClientId, name = s.playerName, skin = s.skin, glove = s.glove, outfit = s.outfit };
            Application.runInBackground = true;
            return true;
        }

        // ---------- internetten: Unity Relay davet kodu ----------
        /// Unity hizmetlerine anonim giriş (oyuncudan hesap istenmez)
        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var opt = new InitializationOptions();
                if (!string.IsNullOrEmpty(Profile)) opt.SetProfile(Profile);
                await UnityServices.InitializeAsync(opt);
            }
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// Dükkânı internete açar: Unity'nin aktarma sunucusundan yer alır, arkadaşların yazacağı davet kodunu üretir.
        /// Modemde kapı açmak gerekmez. Olmazsa done(false) ve LastError.
        public static async void HostOnline(Action<bool> done)
        {
            if (Active || Busy) { done?.Invoke(Active); return; }
            Busy = true; LastError = null;
            bool ok = false; int my = attempt;
            try
            {
                await SignIn();
                var alloc = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
                string code = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
                if (my == attempt && GameManager.I && GameManager.I.started && !Active)
                {
                    Create();
                    utp.SetRelayServerData(alloc.ToRelayServerData("dtls"));
                    ok = StartHost("Ortak oyun açılamadı.");
                    if (ok) { JoinCode = code; Debug.Log($"[AG] Ortak oyun internete açıldı, davet kodu {code} · bölge {alloc.Region}"); }
                }
            }
            catch (Exception e) { LastError = ServiceError(e, false); Debug.LogWarning("[AG] İnternet daveti açılamadı: " + e); if (nm && !nm.IsListening) Kill(); }
            Busy = false;
            done?.Invoke(ok);
        }

        /// Davet koduyla arkadaşının dükkânına bağlanır. Sonuç bağlantı olaylarıyla gelir (katılınca NetSync.Welcomed).
        public static async void JoinOnline(string code, string name, int skin, int glove, int outfit, Action<bool> started)
        {
            if (Active || Busy) { started?.Invoke(false); return; }
            Busy = true; LastError = null;
            bool ok = false; int my = attempt;
            code = CleanCode(code);
            try
            {
                await SignIn();
                var join = await RelayService.Instance.JoinAllocationAsync(code);
                if (my != attempt) { Busy = false; return; }
                Create();
                utp.SetRelayServerData(join.ToRelayServerData("dtls"));
                nm.NetworkConfig.ConnectionData = Hello(name, skin, glove, outfit);
                Players.Clear();
                if (!nm.StartClient()) { LastError = "Bağlantı başlatılamadı."; Kill(); }
                else
                {
                    Register();
                    Application.runInBackground = true;
                    ok = true;
                    Debug.Log($"[AG] {code} davet koduyla bağlanılıyor · bölge {join.Region}");
                }
            }
            catch (Exception e) { LastError = ServiceError(e, true); Debug.LogWarning("[AG] Davet koduyla bağlanılamadı: " + e); if (nm && !nm.IsListening) Kill(); }
            Busy = false;
            started?.Invoke(ok);
        }

        /// "ab3 k9x" → "AB3K9X"
        public static string CleanCode(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in (s ?? "").ToUpperInvariant()) if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
            return sb.ToString();
        }

        /// Yazılan şey davet kodu mu (6 harf/rakam), yoksa adres mi (192.168.1.20, bilgisayar-adi, localhost)?
        public static bool LooksLikeCode(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0 || s.IndexOf('.') >= 0 || s.IndexOf(':') >= 0 || s.IndexOf('-') >= 0) return false;
            if (s.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return false;
            string c = CleanCode(s);
            return c.Length >= 6 && c.Length <= 8 && c.Length >= s.Replace(" ", "").Length;
        }

        /// Hata ya da içindeki hatalardan biri koşula uyuyor mu (Unity hizmetleri hataları iç içe sarar)
        static Exception Find(Exception e, Func<Exception, bool> f)
        {
            for (; e != null; e = e.InnerException)
            {
                if (f(e)) return e;
                if (e is AggregateException ag) foreach (var x in ag.InnerExceptions) { var r = Find(x, f); if (r != null) return r; }
            }
            return null;
        }

        static string ServiceError(Exception e, bool joining)
        {
            string msg = e.Message ?? "";
            if (Find(e, x => x.GetType().Name.Contains("NotLinked")) != null)
                return "Bu kopyada internet daveti henüz açık değil: oyun Unity hizmetlerine bağlanmamış. Aynı ağdakiler adresle katılabilir.";
            if (Find(e, x => x is RelayServiceException) is RelayServiceException re)
            {
                if (re.Reason == RelayExceptionReason.JoinCodeNotFound || re.Reason == RelayExceptionReason.AllocationNotFound || re.Reason == RelayExceptionReason.InvalidRequest)
                    return "Davet kodu bulunamadı. Kodu doğru yazdığından ve kurucunun dükkânda olduğundan emin ol; kurucu oyundan çıktıysa kod geçersizdir.";
                if (re.Reason == RelayExceptionReason.NetworkError) return "İnternete bağlanılamadı. Bağlantını kontrol et.";
                if (re.Reason == RelayExceptionReason.InactiveProject || re.Reason == RelayExceptionReason.Forbidden || re.Reason == RelayExceptionReason.Unauthorized || re.Reason == RelayExceptionReason.PaymentRequired)
                    return "Unity'nin aktarma hizmeti (Relay) bu oyun için açık değil ya da kotası doldu. Aynı ağdakiler adresle katılabilir.";
                if (re.Reason == RelayExceptionReason.NoSuitableRelay || re.Reason == RelayExceptionReason.RateLimited)
                    return "Unity'nin aktarma sunucuları şu an yoğun. Biraz sonra yeniden dene.";
            }
            if (Find(e, x => x is RequestFailedException) is RequestFailedException rf && (rf.ErrorCode == CommonErrorCodes.TransportError || rf.ErrorCode == CommonErrorCodes.Timeout || rf.ErrorCode == CommonErrorCodes.ServiceUnavailable))
                return "Unity'nin sunucusuna ulaşılamadı. İnternet bağlantını kontrol edip yeniden dene.";
            return (joining ? "Davet koduyla bağlanılamadı: " : "İnternet daveti açılamadı: ") + msg;
        }

        /// Arkadaşının dükkânına bağlanır. address: "192.168.1.20" ya da "192.168.1.20:7777"
        public static bool Join(string address, string name, int skin, int glove, int outfit)
        {
            LastError = null;
            string ip = (address ?? "").Trim(); ushort port = Port;
            int colon = ip.LastIndexOf(':');
            if (colon > 0 && ushort.TryParse(ip.Substring(colon + 1), out var p)) { port = p; ip = ip.Substring(0, colon); }
            if (ip == "" || ip.Equals("localhost", StringComparison.OrdinalIgnoreCase)) ip = "127.0.0.1";
            if (!IPAddress.TryParse(ip, out var parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
            {
                try
                {
                    foreach (var a in Dns.GetHostAddresses(ip)) if (a.AddressFamily == AddressFamily.InterNetwork) { ip = a.ToString(); parsed = a; break; }
                }
                catch { }
                if (parsed == null || parsed.AddressFamily != AddressFamily.InterNetwork) { LastError = "Adres anlaşılamadı. Örnek: 192.168.1.20"; return false; }
            }
            Create();
            utp.SetConnectionData(ip, port);
            nm.NetworkConfig.ConnectionData = Hello(name, skin, glove, outfit);
            Players.Clear();
            if (!nm.StartClient()) { LastError = "Bağlantı başlatılamadı."; Kill(); return false; }
            Register();
            Application.runInBackground = true;
            Debug.Log($"[AG] {ip}:{port} adresine bağlanılıyor");
            return true;
        }

        /// Ortak oyundan çıkar (kurucuysa herkesin bağlantısı kopar)
        public static void Leave()
        {
            attempt++;
            if (nm && nm.IsListening) nm.Shutdown(true);
            Kill();
        }

        static void Kill()
        {
            if (NetSync.I) NetSync.I.Clear();
            if (nm)
            {
                nm.OnClientConnectedCallback -= OnConnected;
                nm.OnClientDisconnectCallback -= OnDisconnected;
                var go = nm.gameObject;
                // Önce NetworkManager kapanmalı: bağlantıları, taşıma katmanı (UnityTransport) daha silinmeden kapatır.
                // İkisi aynı karede birlikte silinirse Unity önce taşıma katmanını siler, kapanış silinmiş
                // bağlantıya dokunur ve oyun çöker.
                UnityEngine.Object.DestroyImmediate(nm);
                UnityEngine.Object.Destroy(go);
            }
            nm = null; utp = null; JoinCode = null;
            Players.Clear(); approved.Clear();
        }

        // ---------- bağlantı olayları ----------
        static void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse res)
        {
            res.CreatePlayerObject = false;
            if (req.ClientNetworkId == HostId) { res.Approved = true; return; }
            try
            {
                var r = new BinaryReader(new MemoryStream(req.Payload));
                int ver = r.ReadInt32();
                var p = new NetPlayer { id = req.ClientNetworkId, name = r.ReadString(), skin = r.ReadInt32(), glove = r.ReadInt32(), outfit = r.ReadInt32() };
                if (ver != Version) { res.Approved = false; res.Reason = "Oyun sürümleri farklı. İki bilgisayarda da Köpük Garaj'ın aynı sürümü olmalı."; return; }
                if (Players.Count + approved.Count >= MaxPlayers) { res.Approved = false; res.Reason = $"Dükkân dolu: en fazla {MaxPlayers} kişi birlikte çalışabilir."; return; }
                if (!GameManager.I || !GameManager.I.started) { res.Approved = false; res.Reason = "Kurucu henüz dükkâna girmedi."; return; }
                p.name = Kimlik.Clean(p.name, Kimlik.PlayerMax);
                if (p.name == "") p.name = "Usta";
                // aynı adda iki kişi olmasın
                string baseName = p.name; int n = 2;
                bool Taken(string nm2) { foreach (var q in Players.Values) if (q.name == nm2) return true; foreach (var q in approved.Values) if (q.name == nm2) return true; return false; }
                while (Taken(p.name)) p.name = $"{baseName} {n++}";
                p.skin = Mathf.Clamp(p.skin, 0, Kimlik.Skins.Length - 1); p.glove = Mathf.Clamp(p.glove, 0, Kimlik.Gloves.Length - 1); p.outfit = Mathf.Clamp(p.outfit, 0, Kimlik.Outfits.Length - 1);
                approved[p.id] = p;
                res.Approved = true;
            }
            catch (Exception e) { res.Approved = false; res.Reason = "Bağlantı bilgisi okunamadı."; Debug.LogWarning("[AG] " + e.Message); }
        }

        static void OnConnected(ulong id)
        {
            if (nm.IsServer)
            {
                if (id == HostId) return;
                if (!approved.TryGetValue(id, out var p)) { nm.DisconnectClient(id, "Bağlantı onaylanmadı."); return; }
                approved.Remove(id);
                Players[id] = p;
                if (NetSync.I) NetSync.I.HostJoined(p);
            }
            else Debug.Log($"[AG] Bağlandı, numaram {nm.LocalClientId}. Dükkânın durumu bekleniyor.");
        }

        static void OnDisconnected(ulong id)
        {
            if (!nm) return;
            if (nm.IsServer)
            {
                approved.Remove(id);
                if (Players.TryGetValue(id, out var p)) { Players.Remove(id); if (NetSync.I) NetSync.I.HostLeft(p); }
            }
            else
            {
                string why = nm.DisconnectReason;
                LastError = !string.IsNullOrEmpty(why) ? why
                    : NetSync.Welcomed ? "Kurucuyla bağlantı koptu. Dükkânı kapatmış ya da internet bağlantısı gitmiş olabilir."
                    : "Bağlanılamadı. Davet kodunu ya da adresi, kurucunun ortak oyunu açtığını ve güvenlik duvarı iznini kontrol et.";
                Debug.Log("[AG] Bağlantı bitti: " + LastError);
                if (NetSync.I) NetSync.I.ClientLost();
            }
        }

        public static void Kick(ulong id, string reason) { if (IsHost && id != HostId) nm.DisconnectClient(id, reason); }

        // ---------- gönderme ----------
        static readonly List<ulong> targets = new List<ulong>();

        static void SendRaw(byte[] data, int len, IReadOnlyList<ulong> to, bool reliable)
        {
            if (!Active || to.Count == 0) return;
            var alloc = len < 16 * 1024 ? Allocator.Temp : Allocator.Persistent;
            var w = new FastBufferWriter(len + 8, alloc);
            try
            {
                w.WriteValueSafe(len);
                w.WriteBytesSafe(data, len);
                nm.CustomMessagingManager.SendNamedMessage(Channel, to, w, reliable ? NetworkDelivery.ReliableFragmentedSequenced : NetworkDelivery.UnreliableSequenced);
            }
            finally { w.Dispose(); }
        }

        /// Tek bir oyuncuya
        public static void SendTo(ulong id, Pack p, bool reliable = true)
        {
            if (id == LocalId) return;
            targets.Clear(); targets.Add(id);
            SendRaw(p.Buffer, p.Length, targets, reliable);
        }

        /// Kurucuya (katılımcıdan)
        public static void SendHost(Pack p, bool reliable = true) { if (IsClient) SendTo(HostId, p, reliable); }

        /// Kurucudan tüm katılımcılara (istenirse biri hariç)
        public static void SendAll(Pack p, bool reliable = true, ulong except = ulong.MaxValue)
        {
            if (!IsHost) return;
            targets.Clear();
            foreach (var id in NetSync.Ready) if (id != except && id != LocalId) targets.Add(id);
            if (targets.Count > 0) SendRaw(p.Buffer, p.Length, targets, reliable);
        }

        /// Bu bilgisayarın yerel ağdaki IPv4 adresleri (arkadaşlar bunlardan birine bağlanır)
        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                foreach (var a in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a) && !list.Contains(a.ToString())) list.Add(a.ToString());
            }
            catch { }
            if (list.Count == 0) list.Add("127.0.0.1");
            return list;
        }
    }

    /// İleti yazıcısı: ileti türü, ardından alanlar
    public class Pack
    {
        readonly MemoryStream ms = new MemoryStream(256);
        public readonly BinaryWriter W;
        public Pack(NetSync.M type) { W = new BinaryWriter(ms); W.Write((byte)type); }
        public byte[] Buffer => ms.GetBuffer();
        public int Length => (int)ms.Length;
        public Pack V(Vector3 v) { W.Write(v.x); W.Write(v.y); W.Write(v.z); return this; }
        public Pack H(float f) { W.Write(Mathf.FloatToHalf(f)); return this; }
        public Pack C(Color c) { W.Write(c.r); W.Write(c.g); W.Write(c.b); return this; }
        public Pack S(string s) { W.Write(s ?? ""); return this; }
        public Pack Bytes(byte[] b) { W.Write(b.Length); W.Write(b); return this; }
    }

    public static class ReadExt
    {
        public static Vector3 V(this BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        public static float H(this BinaryReader r) => Mathf.HalfToFloat(r.ReadUInt16());
        public static Color C(this BinaryReader r) => new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        public static byte[] Bytes(this BinaryReader r) { int n = r.ReadInt32(); return r.ReadBytes(n); }
    }
}
