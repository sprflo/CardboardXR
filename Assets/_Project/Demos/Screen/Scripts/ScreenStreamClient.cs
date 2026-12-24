using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace CardboardXR.Demos.Screen
{
    public enum ScreenStreamState
    {
        Idle,
        Connecting,
        Connected,
        Error,
    }

    // Receives JPEG frames from the Windows CardboardXR Screen sender. One background thread owns
    // the socket and keeps only the newest frame, so a slow renderer cannot build a queue of old
    // pictures. The frame is length-prefixed (four bytes, big-endian) and decoded by ScreenDemo on
    // Unity's main thread. Connection failures retry until Stop; the UI polls State/Message.
    public sealed class ScreenStreamClient
    {
        const int k_ConnectTimeoutMs = 3000;
        const int k_ReconnectDelayMs = 1500;
        const int k_ReadTimeoutMs = 10000;
        const string k_ReachError =
            "Can't reach the PC. Check CardboardXR Screen is running, the address is right, and both devices are on the same Wi-Fi.";

        readonly object m_Lock = new object();
        Thread m_Thread;
        TcpClient m_Client;
        volatile bool m_Running;
        int m_Generation;
        string m_Host = "";
        int m_Port = ScreenRules.k_DefaultPort;
        ScreenStreamState m_State = ScreenStreamState.Idle;
        string m_Message = "";
        string m_Detail = "";
        float m_Fps;
        byte[] m_LatestFrame;
        int m_FrameVersion;

        public ScreenStreamState State
        {
            get { lock (m_Lock) return m_State; }
        }

        public string Message
        {
            get { lock (m_Lock) return m_Message; }
        }

        public string Detail
        {
            get { lock (m_Lock) return m_Detail; }
        }

        public float Fps
        {
            get { lock (m_Lock) return m_Fps; }
        }

        public string Host
        {
            get { lock (m_Lock) return m_Host; }
        }

        public int Port
        {
            get { lock (m_Lock) return m_Port; }
        }

        public int FrameVersion
        {
            get { lock (m_Lock) return m_FrameVersion; }
        }

        public void Start(string host, int port)
        {
            Stop();
            host = host ?? "";
            Thread thread;
            lock (m_Lock)
            {
                var generation = ++m_Generation;
                m_Host = host;
                m_Port = port;
                m_State = ScreenStreamState.Connecting;
                m_Message = "";
                m_Detail = "";
                m_Fps = 0f;
                m_LatestFrame = null;
                m_Running = true;
                thread = new Thread(() => Worker(generation, host, port))
                {
                    IsBackground = true,
                    Name = "CardboardXR Screen",
                };
                m_Thread = thread;
            }
            thread.Start();
        }

        public void Stop()
        {
            Thread thread;
            TcpClient client;
            lock (m_Lock)
            {
                m_Running = false;
                m_Generation++;
                m_State = ScreenStreamState.Idle;
                m_Message = "";
                m_Detail = "";
                m_Fps = 0f;
                m_LatestFrame = null;
                client = m_Client;
                m_Client = null;
                thread = m_Thread;
                m_Thread = null;
            }

            if (client != null)
                CloseQuietly(client);
            if (thread != null && thread != Thread.CurrentThread && thread.IsAlive)
            {
                try
                {
                    thread.Join(700);
                }
                catch (Exception)
                {
                    // A background receiver that is already exiting is fine.
                }
            }
        }

        // Returns the newest received frame once. Frames that arrive while the main thread is busy
        // replace older ones rather than queueing.
        public bool TryTakeLatestFrame(out byte[] frame)
        {
            lock (m_Lock)
            {
                if (m_LatestFrame == null)
                {
                    frame = null;
                    return false;
                }
                frame = m_LatestFrame;
                m_LatestFrame = null;
                return true;
            }
        }

        void Worker(int generation, string host, int port)
        {
            while (m_Running && IsCurrent(generation))
            {
                var client = new TcpClient();
                try
                {
                    lock (m_Lock)
                    {
                        if (generation != m_Generation)
                            return;
                        m_Client = client;
                        m_State = ScreenStreamState.Connecting;
                        m_Message = "";
                        m_Detail = "";
                        m_Fps = 0f;
                    }

                    var connecting = client.ConnectAsync(host, port);
                    if (!connecting.Wait(k_ConnectTimeoutMs))
                        throw new TimeoutException("The PC did not answer.");

                    if (!m_Running || !IsCurrent(generation))
                        return;

                    client.NoDelay = true;
                    client.ReceiveTimeout = k_ReadTimeoutMs;
                    SetConnected(generation);

                    var stream = client.GetStream();
                    var lengthBytes = new byte[4];
                    var framesThisSecond = 0;
                    var fpsStart = DateTime.UtcNow;
                    while (m_Running && IsCurrent(generation))
                    {
                        if (!ReadExact(stream, lengthBytes, 4))
                            throw new EndOfStreamException("The PC closed the stream.");

                        var length = (lengthBytes[0] << 24) | (lengthBytes[1] << 16) |
                                     (lengthBytes[2] << 8) | lengthBytes[3];
                        if (!ScreenRules.IsValidFrameLength(length))
                            throw new InvalidDataException("Bad frame length.");

                        var frame = new byte[length];
                        if (!ReadExact(stream, frame, length))
                            throw new EndOfStreamException("The PC closed the stream.");

                        lock (m_Lock)
                        {
                            if (generation != m_Generation)
                                break;
                            m_LatestFrame = frame;
                            m_FrameVersion++;
                        }

                        framesThisSecond++;
                        var elapsed = (DateTime.UtcNow - fpsStart).TotalSeconds;
                        if (elapsed >= 1.0)
                        {
                            lock (m_Lock)
                            {
                                if (generation == m_Generation)
                                    m_Fps = (float)(framesThisSecond / elapsed);
                            }
                            framesThisSecond = 0;
                            fpsStart = DateTime.UtcNow;
                        }
                    }
                }
                catch (Exception exception)
                {
                    if (!m_Running || !IsCurrent(generation))
                        break;
                    SetError(generation, exception.Message);
                    WaitWhileRunning(k_ReconnectDelayMs);
                }
                finally
                {
                    CloseQuietly(client);
                    lock (m_Lock)
                    {
                        if (generation == m_Generation)
                            m_Client = null;
                    }
                }
            }
        }

        void SetConnected(int generation)
        {
            lock (m_Lock)
            {
                if (generation != m_Generation)
                    return;
                m_State = ScreenStreamState.Connected;
                m_Message = "";
                m_Detail = "";
            }
        }

        void SetError(int generation, string detail)
        {
            lock (m_Lock)
            {
                if (generation != m_Generation)
                    return;
                m_State = ScreenStreamState.Error;
                m_Message = k_ReachError;
                m_Detail = detail ?? "";
                m_Fps = 0f;
            }
        }

        bool IsCurrent(int generation)
        {
            lock (m_Lock)
                return generation == m_Generation;
        }

        void WaitWhileRunning(int milliseconds)
        {
            var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (m_Running && DateTime.UtcNow < until)
                Thread.Sleep(100);
        }

        static bool ReadExact(NetworkStream stream, byte[] buffer, int count)
        {
            var offset = 0;
            while (offset < count)
            {
                var read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    return false;
                offset += read;
            }
            return true;
        }

        static void CloseQuietly(TcpClient client)
        {
            if (client == null)
                return;
            try
            {
                client.Close();
            }
            catch (Exception)
            {
                // Already closed.
            }
        }
    }
}
