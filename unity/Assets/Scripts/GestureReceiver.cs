using System;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HandDodger
{
    public enum HandGesture { None, Point, Fist, Open, Peace }

    public struct HandState
    {
        public float x, y;            // 0..1, x left->right, y bottom->top
        public HandGesture gesture;
        public float confidence;
        public bool tracked;
    }

    /// <summary>
    /// Listens for UDP packets from python/gesture_sender.py on a background thread.
    /// Packet text: "x,y,gesture,confidence,tracked"   e.g. "0.43,0.61,fist,0.97,1"
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GestureReceiver : MonoBehaviour
    {
        public int port = 5055;
        public float timeoutSeconds = 0.6f;

        UdpClient client;
        Thread thread;
        volatile bool running;
        readonly object gate = new object();
        HandState latest;
        long lastPacketMs = -100000;
        int packets;
        readonly Stopwatch clock = Stopwatch.StartNew();

        /// <summary>True while packets from the Python bridge keep arriving.</summary>
        public bool Linked { get; private set; }
        /// <summary>The newest hand data (tracked is false if the link is down or no hand is visible).</summary>
        public HandState Current { get; private set; }
        public bool HasHand { get { return Linked && Current.tracked; } }
        public int PacketCount { get { return packets; } }
        public string Error { get; private set; }

        void Awake()
        {
            Application.runInBackground = true; // keep receiving while the Python window has focus
            try
            {
                client = new UdpClient(AddressFamily.InterNetwork);
                client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                client.Client.Bind(new IPEndPoint(IPAddress.Loopback, port));
                running = true;
                thread = new Thread(Listen) { IsBackground = true, Name = "HandDodger UDP" };
                thread.Start();
            }
            catch (Exception e)
            {
                Error = e.Message;
                Debug.LogWarning("Hand Dodger: could not open UDP port " + port + " (" + e.Message + "). Keyboard controls only.");
            }
        }

        void Listen()
        {
            IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                try
                {
                    byte[] data = client.Receive(ref remote);
                    Parse(Encoding.ASCII.GetString(data));
                }
                catch (SocketException)
                {
                    if (!running) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception)
                {
                    // ignore malformed packets
                }
            }
        }

        void Parse(string text)
        {
            string[] p = text.Trim().Split(',');
            if (p.Length < 5) return;
            HandState s = new HandState();
            float x, y, c;
            if (!float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)) return;
            if (!float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) return;
            float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out c);
            s.x = Mathf.Clamp01(x);
            s.y = Mathf.Clamp01(y);
            s.confidence = c;
            s.tracked = p[4].Trim() == "1";
            switch (p[2].Trim().ToLowerInvariant())
            {
                case "point": s.gesture = HandGesture.Point; break;
                case "fist": s.gesture = HandGesture.Fist; break;
                case "open": s.gesture = HandGesture.Open; break;
                case "peace": s.gesture = HandGesture.Peace; break;
                default: s.gesture = HandGesture.None; break;
            }
            lock (gate)
            {
                latest = s;
                lastPacketMs = clock.ElapsedMilliseconds;
                packets++;
            }
        }

        void Update()
        {
            HandState s;
            long last;
            lock (gate)
            {
                s = latest;
                last = lastPacketMs;
            }
            Linked = (clock.ElapsedMilliseconds - last) < (long)(timeoutSeconds * 1000f);
            if (!Linked) s.tracked = false;
            Current = s;
        }

        void OnDestroy()
        {
            running = false;
            try { if (client != null) client.Close(); } catch (Exception) { }
            try { if (thread != null && thread.IsAlive) thread.Join(200); } catch (Exception) { }
        }
    }
}
