using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace ParticleCourse.GazeDemo
{
    public sealed class UdpGazeReceiver : MonoBehaviour
    {
        [SerializeField] private int listenPort = 5052;
        [SerializeField] private float staleAfterSeconds = 0.75f;

        private readonly object messageLock = new object();
        private UdpClient client;
        private Thread receiveThread;
        private string pendingJson;
        private volatile bool keepRunning;
        private float lastPacketRealtime = float.NegativeInfinity;
        private int activePort;

        public GazePacket LatestPacket { get; private set; }
        public bool HasFreshSample => LatestPacket != null &&
                                      Time.realtimeSinceStartup - lastPacketRealtime <= staleAfterSeconds;
        public int ListenPort => activePort > 0 ? activePort : listenPort;

        private void OnEnable()
        {
            StartReceiver();
        }

        private void Update()
        {
            string json = null;
            lock (messageLock)
            {
                if (!string.IsNullOrWhiteSpace(pendingJson))
                {
                    json = pendingJson;
                    pendingJson = null;
                }
            }

            if (json == null)
            {
                return;
            }

            try
            {
                GazePacket parsed = JsonUtility.FromJson<GazePacket>(json);
                if (parsed != null)
                {
                    LatestPacket = parsed;
                    lastPacketRealtime = Time.realtimeSinceStartup;
                }
            }
            catch (ArgumentException)
            {
                // Ignore malformed packets and keep the last valid sample.
            }
        }

        private void OnDisable()
        {
            StopReceiver();
        }

        private void OnApplicationQuit()
        {
            StopReceiver();
        }

        private void StartReceiver()
        {
            if (receiveThread != null)
            {
                return;
            }

            try
            {
                activePort = ResolveListenPort();
                client = new UdpClient(new IPEndPoint(IPAddress.Loopback, activePort));
                client.Client.ReceiveTimeout = 250;
                keepRunning = true;
                receiveThread = new Thread(ReceiveLoop)
                {
                    IsBackground = true,
                    Name = "OpenFace UDP gaze receiver"
                };
                receiveThread.Start();
            }
            catch (SocketException exception)
            {
                Debug.LogError($"Cannot listen for gaze data on UDP {activePort}: {exception.Message}");
                StopReceiver();
            }
        }

        private int ResolveListenPort()
        {
            string overrideValue = Environment.GetEnvironmentVariable("GAZE_UDP_PORT");
            return int.TryParse(overrideValue, out int overridePort) && overridePort > 0 && overridePort <= 65535
                ? overridePort
                : listenPort;
        }

        private void ReceiveLoop()
        {
            IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
            while (keepRunning)
            {
                try
                {
                    byte[] bytes = client.Receive(ref sender);
                    string json = Encoding.UTF8.GetString(bytes);
                    lock (messageLock)
                    {
                        pendingJson = json;
                    }
                }
                catch (SocketException exception) when (exception.SocketErrorCode == SocketError.TimedOut)
                {
                    // Timeout lets the background thread notice shutdown quickly.
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    if (keepRunning)
                    {
                        Thread.Sleep(50);
                    }
                }
            }
        }

        private void StopReceiver()
        {
            keepRunning = false;
            client?.Close();
            client = null;

            if (receiveThread != null && receiveThread.IsAlive)
            {
                receiveThread.Join(500);
            }

            receiveThread = null;
        }
    }
}
