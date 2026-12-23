using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

internal sealed class Updates
{
    private const string Releases = "https://github.com/jichoi33/Pause/releases/";
    private static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
    private static readonly string Live = Path.Combine(Folder, "Pause.exe");
    private static readonly string Helper = Path.Combine(Folder, "Pause.Update.exe");
    private static readonly string Staged = Path.Combine(Folder, "Pause.new");
    private static readonly string Backup = Path.Combine(Folder, "Pause.previous");
    internal static readonly Version Current = Assembly.GetExecutingAssembly().GetName().Version;
    internal readonly Version Version;
    private readonly string digest;

    internal Updates(string manifest)
    {
        string[] parts = manifest.Trim().Split(' ');
        Version parsed;
        if (parts.Length != 2 || !System.Version.TryParse(parts[0], out parsed) ||
            parsed.Build < 0 || parsed.Revision >= 0 || parsed.ToString() != parts[0] ||
            parts[1].Length != 64 || !Array.TrueForAll(parts[1].ToCharArray(), Uri.IsHexDigit))
            throw new InvalidDataException("Invalid update information.");
        Version = new Version(parsed.Major, parsed.Minor, parsed.Build, 0);
        digest = parts[1];
    }

    private sealed class Client : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            WebRequest request = base.GetWebRequest(address);
            request.Timeout = 20000;
            HttpWebRequest http = request as HttpWebRequest;
            if (http != null) http.ReadWriteTimeout = 20000;
            return request;
        }
    }

    internal static Updates Check()
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        using (Client client = new Client())
            return new Updates(client.DownloadString(Releases + "latest/download/Pause.version"));
    }

    internal static void Verify(string file, string expected, Version version)
    {
        using (SHA256 hash = SHA256.Create())
        using (FileStream stream = File.OpenRead(file))
        {
            string actual = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
            if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The download failed its SHA-256 check.");
        }
        AssemblyName assembly = AssemblyName.GetAssemblyName(file);
        if (assembly.Name != "Pause" || assembly.Version != version || version <= Current)
            throw new InvalidDataException("Unexpected application version.");
    }

    internal void Download()
    {
        using (Client client = new Client())
            client.DownloadFile(Releases + "download/v" + Version.ToString(3) + "/Pause.exe", Staged);
        Verify(Staged, digest, Version);
    }

    internal void Install()
    {
        File.Copy(Live, Helper, true);
        Process.Start(Helper, "--apply-update " + Process.GetCurrentProcess().Id + " " + Version.ToString(3) + " " + digest);
    }

    internal static void Apply(string[] args)
    {
        if (!Application.ExecutablePath.Equals(Helper, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            Updates update = new Updates(args[2] + " " + args[3]);
            int parent = int.Parse(args[1], CultureInfo.InvariantCulture);
            try
            {
                using (Process process = Process.GetProcessById(parent))
                    if (!process.WaitForExit(15000)) throw new IOException("Pause is still running.");
            }
            catch (ArgumentException) { /* Parent already exited. */ }
            using (Mutex mutex = new Mutex(false, Program.SessionMutex))
            {
                try { if (!mutex.WaitOne(0)) throw new IOException("Pause has reopened. Try again later."); }
                catch (AbandonedMutexException) { }
                try
                {
                    Verify(Staged, update.digest, update.Version);
                    if (AssemblyName.GetAssemblyName(Live).Version != Current)
                        throw new IOException("Pause has changed since the download.");
                    File.Replace(Staged, Live, Backup);
                }
                finally { mutex.ReleaseMutex(); }
            }
            try { Process.Start(Live); }
            catch
            {
                File.Replace(Backup, Live, null);
                throw;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Update failed. Reopen Pause to try again.\n\n" + ex.Message, "Pause");
        }
    }
}
