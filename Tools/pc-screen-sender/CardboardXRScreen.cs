using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace CardboardXRScreen
{
    internal static class Program
    {
        const int k_DefaultPort = 9090;

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        static int Main(string[] args)
        {
            SetProcessDPIAware();

            var port = k_DefaultPort;
            var fps = 20;
            var width = 1920;
            var quality = 65;
            if (!ParseArguments(args, ref port, ref fps, ref width, ref quality))
                return 1;

            try
            {
                var listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                Console.WriteLine("CardboardXR Screen - PC sender");
                Console.WriteLine("TCP port: " + port);
                Console.WriteLine("Stream: up to " + width + " px wide, " + fps + " fps, JPEG quality " + quality);
                PrintAddresses();
                Console.WriteLine();
                Console.WriteLine("On the iPhone: CardboardXR -> PC Screen -> Set PC IP.");
                Console.WriteLine("Enter one of the IPv4 addresses above (not 127.0.0.1).");
                Console.WriteLine("The phone and this PC must be on the same Wi-Fi.");
                Console.WriteLine("If Windows asks about firewall access, allow private networks.");
                Console.WriteLine("Waiting for the iPhone to connect...");
                Console.WriteLine("Press Ctrl+C to stop.");

                while (true)
                {
                    var client = listener.AcceptTcpClient();
                    Console.WriteLine();
                    Console.WriteLine("Connected: " + client.Client.RemoteEndPoint);
                    try
                    {
                        SendFrames(client, port, fps, width, quality);
                    }
                    catch (Exception exception)
                    {
                        Console.WriteLine("Client stopped: " + exception.Message);
                    }
                    finally
                    {
                        try { client.Close(); } catch { }
                    }
                    Console.WriteLine("Waiting for the iPhone to connect...");
                }
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("CardboardXR Screen failed to start: " + exception.Message);
                if (exception is SocketException)
                    Console.Error.WriteLine("If the port is busy, close the other sender or pass --port <port>.");
                return 1;
            }
        }

        static bool ParseArguments(string[] args, ref int port, ref int fps, ref int width, ref int quality)
        {
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i].ToLowerInvariant();
                if (arg == "--help" || arg == "-h" || arg == "/?")
                {
                    Console.WriteLine("Usage: CardboardXRScreen.exe [--port 9090] [--fps 20] [--width 1920] [--quality 65]");
                    Console.WriteLine("The iPhone's PC Screen demo uses port 9090 unless you type an explicit :port.");
                    return false;
                }
                if (arg != "--port" && arg != "--fps" && arg != "--width" && arg != "--quality")
                {
                    Console.Error.WriteLine("Unknown argument: " + args[i]);
                    return false;
                }
                int value;
                if (i + 1 >= args.Length || !int.TryParse(args[i + 1], out value))
                {
                    Console.Error.WriteLine("Missing or invalid value for " + args[i]);
                    return false;
                }
                i++;
                if (arg == "--port") port = value;
                else if (arg == "--fps") fps = value;
                else if (arg == "--width") width = value;
                else if (arg == "--quality") quality = value;
            }
            if (port < 1 || port > 65535)
            {
                Console.Error.WriteLine("Port must be between 1 and 65535.");
                return false;
            }
            if (fps < 1 || fps > 30)
            {
                Console.Error.WriteLine("FPS must be between 1 and 30.");
                return false;
            }
            if (width < 320 || width > 3840)
            {
                Console.Error.WriteLine("Width must be between 320 and 3840.");
                return false;
            }
            if (quality < 30 || quality > 95)
            {
                Console.Error.WriteLine("Quality must be between 30 and 95.");
                return false;
            }
            return true;
        }

        static void PrintAddresses()
        {
            var any = false;
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    continue;
                var hasGateway = false;
                foreach (var gateway in nic.GetIPProperties().GatewayAddresses)
                {
                    if (gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !gateway.Address.Equals(IPAddress.Any))
                    {
                        hasGateway = true;
                        break;
                    }
                }
                foreach (var address in nic.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork)
                        continue;
                    var ip = address.Address.ToString();
                    if (ip.StartsWith("169.254."))
                        continue;
                    Console.WriteLine("  " + ip + "  (" + nic.Name + (hasGateway ? ", LAN" : "") + ")");
                    any = true;
                }
            }
            if (!any)
                Console.WriteLine("  No local IPv4 address found. Check Wi-Fi/Ethernet.");
        }

        static void SendFrames(TcpClient client, int port, int fps, int width, int quality)
        {
            client.NoDelay = true;
            client.SendTimeout = 5000;
            var screen = new ScreenCapture(width, quality);
            try
            {
                using (var stream = client.GetStream())
                {
                    var report = Stopwatch.StartNew();
                    var received = 0;
                    var bytes = 0L;
                    while (true)
                    {
                        var frameClock = Stopwatch.StartNew();
                        int frameWidth, frameHeight;
                        var jpeg = screen.Capture(out frameWidth, out frameHeight);
                        var packet = new byte[4 + jpeg.Length];
                        packet[0] = (byte)(jpeg.Length >> 24);
                        packet[1] = (byte)(jpeg.Length >> 16);
                        packet[2] = (byte)(jpeg.Length >> 8);
                        packet[3] = (byte)jpeg.Length;
                        Buffer.BlockCopy(jpeg, 0, packet, 4, jpeg.Length);
                        stream.Write(packet, 0, packet.Length);
                        received++;
                        bytes += packet.Length;

                        if (report.ElapsedMilliseconds >= 5000)
                        {
                            var seconds = report.Elapsed.TotalSeconds;
                            Console.WriteLine(string.Format(
                                "Streaming {0}x{1}, {2:F1} fps, {3:F0} KB/s",
                                frameWidth, frameHeight, received / seconds, bytes / seconds / 1024.0));
                            report.Reset();
                            report.Start();
                            received = 0;
                            bytes = 0L;
                        }

                        var wait = (1000 / fps) - (int)frameClock.ElapsedMilliseconds;
                        if (wait > 0)
                            Thread.Sleep(wait);
                    }
                }
            }
            finally
            {
                screen.Dispose();
            }
        }
    }

    internal sealed class ScreenCapture : IDisposable
    {
        readonly Rectangle m_Bounds;
        readonly Bitmap m_Raw;
        readonly Bitmap m_Scaled;
        readonly Graphics m_RawGraphics;
        readonly Graphics m_ScaledGraphics;
        readonly ImageCodecInfo m_Jpeg;
        readonly EncoderParameters m_EncoderParameters;
        readonly MemoryStream m_Stream;

        public ScreenCapture(int maxWidth, int quality)
        {
            m_Bounds = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            if (m_Bounds.Width <= 0 || m_Bounds.Height <= 0)
                throw new InvalidOperationException("No primary screen was found.");

            var scale = Math.Min(1.0, (double)maxWidth / m_Bounds.Width);
            var targetWidth = Math.Max(1, (int)Math.Round(m_Bounds.Width * scale));
            var targetHeight = Math.Max(1, (int)Math.Round(m_Bounds.Height * scale));

            m_Raw = new Bitmap(m_Bounds.Width, m_Bounds.Height, PixelFormat.Format32bppArgb);
            m_Scaled = new Bitmap(targetWidth, targetHeight, PixelFormat.Format24bppRgb);
            m_RawGraphics = Graphics.FromImage(m_Raw);
            m_ScaledGraphics = Graphics.FromImage(m_Scaled);
            m_ScaledGraphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            m_ScaledGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            m_ScaledGraphics.SmoothingMode = SmoothingMode.HighQuality;
            m_ScaledGraphics.CompositingQuality = CompositingQuality.HighQuality;

            foreach (var encoder in ImageCodecInfo.GetImageEncoders())
            {
                if (encoder.FormatID == ImageFormat.Jpeg.Guid)
                {
                    m_Jpeg = encoder;
                    break;
                }
            }
            if (m_Jpeg == null)
                throw new InvalidOperationException("No JPEG encoder is available.");

            m_EncoderParameters = new EncoderParameters(1);
            m_EncoderParameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
            m_Stream = new MemoryStream();
        }

        public byte[] Capture(out int width, out int height)
        {
            m_RawGraphics.CopyFromScreen(m_Bounds.Left, m_Bounds.Top, 0, 0, m_Bounds.Size,
                CopyPixelOperation.SourceCopy);
            m_ScaledGraphics.DrawImage(m_Raw,
                new Rectangle(0, 0, m_Scaled.Width, m_Scaled.Height),
                0, 0, m_Raw.Width, m_Raw.Height, GraphicsUnit.Pixel);
            m_Stream.SetLength(0);
            m_Stream.Position = 0;
            m_Scaled.Save(m_Stream, m_Jpeg, m_EncoderParameters);
            width = m_Scaled.Width;
            height = m_Scaled.Height;
            return m_Stream.ToArray();
        }

        public void Dispose()
        {
            m_Stream.Dispose();
            m_EncoderParameters.Dispose();
            m_RawGraphics.Dispose();
            m_ScaledGraphics.Dispose();
            m_Raw.Dispose();
            m_Scaled.Dispose();
        }
    }
}
