using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;

namespace SteamVRSimMode
{
    internal static class SimRuntime
    {
        // Process.ProcessName leaves off the .exe extension. Exclude launchers and helpers.
        private static readonly HashSet<string> SimNames = new HashSet<string>(
            new[] { "iRacingSim64DX11", "RRRE64", "RRRE", "SPLIT FPV Drone Racing", "F1_2016" },
            StringComparer.OrdinalIgnoreCase);

        private sealed class Snapshot
        {
            internal readonly HashSet<int> Sims = new HashSet<int>();
            internal int Server, Compositor;
            internal string Bin;

            internal bool Matches(Snapshot other)
            {
                return other != null && Server == other.Server && Compositor == other.Compositor
                    && String.Equals(Bin, other.Bin, StringComparison.OrdinalIgnoreCase);
            }
        }

        // Discover both runtime processes in the current Windows session. Never launch SteamVR.
        private static Snapshot Scan(int session)
        {
            var result = new Snapshot();
            Process server = null, compositor = null;
            Process[] processes = Process.GetProcesses();
            try
            {
                foreach (Process p in processes)
                {
                    string name = p.ProcessName;
                    if (p.SessionId != session) continue;
                    if (SimNames.Contains(name)) result.Sims.Add(p.Id);
                    if (String.Equals(name, "vrserver", StringComparison.OrdinalIgnoreCase))
                    {
                        if (server != null) return null;
                        server = p;
                    }
                    if (String.Equals(name, "vrcompositor", StringComparison.OrdinalIgnoreCase))
                    {
                        if (compositor != null) return null;
                        compositor = p;
                    }
                }
                if (result.Sims.Count == 0 || server == null || compositor == null) return null;
                string bin = Path.GetDirectoryName(server.MainModule.FileName);
                string second = Path.GetDirectoryName(compositor.MainModule.FileName);
                if (!String.Equals(bin, second, StringComparison.OrdinalIgnoreCase)) return null;
                result.Server = server.Id;
                result.Compositor = compositor.Id;
                result.Bin = bin;
                return result;
            }
            finally
            {
                foreach (Process p in processes) p.Dispose();
            }
        }

        [DataContract]
        private sealed class OpenVrPaths
        {
            [DataMember(Name = "runtime")]
            public string[] Runtime { get; set; }
        }

        private static bool Registered(string bin)
        {
            string path = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData), "openvr", "openvrpaths.vrpath");
            var serializer = new DataContractJsonSerializer(typeof(OpenVrPaths));
            using (Stream stream = File.OpenRead(path))
            {
                var paths = (OpenVrPaths)serializer.ReadObject(stream);
                if (paths == null || paths.Runtime == null) return false;
                foreach (string root in paths.Runtime)
                {
                    if (String.IsNullOrEmpty(root) || root.Length < 3 || root[1] != ':' ||
                        (root[2] != '\\' && root[2] != '/')) continue;
                    string expected = Path.GetFullPath(Path.Combine(root, "bin", "win64"));
                    if (String.Equals(expected, bin, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            return false;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
        [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("kernel32.dll")]
        private static extern bool FreeLibrary(IntPtr module);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate uint Init(ref int error, int type);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void Shutdown();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        private delegate IntPtr GetInterface(string name, ref int error);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ScenePid();
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool Visible();

        private static T Function<T>(IntPtr pointer) where T : class
        {
            if (pointer == IntPtr.Zero) throw new InvalidOperationException("Missing OpenVR function.");
            return (T)(object)Marshal.GetDelegateForFunctionPointer(pointer, typeof(T));
        }

        // Use only these exact versions and their zero-based slots in Valve's openvr_capi.h.
        // https://github.com/ValveSoftware/openvr/blob/0924064316de3effbcd1acf1e309182a2deb1c05/headers/openvr_capi.h
        private static T Method<T>(GetInterface get, string version, int slot) where T : class
        {
            int error = 0;
            IntPtr table = get("FnTable:" + version, ref error);
            if (error != 0 || table == IntPtr.Zero)
                throw new InvalidOperationException("Unavailable OpenVR interface " + version);
            return Function<T>(Marshal.ReadIntPtr(table, slot * IntPtr.Size));
        }

        private static int Eligible(Snapshot state, ScenePid scene, Visible visible)
        {
            int id = scene();
            return id > 0 && state.Sims.Contains(id) && visible() && scene() == id ? id : 0;
        }

        private static void Hide(string bin, Action<string> log)
        {
            var info = new ProcessStartInfo(Path.Combine(bin, "vrcmd.exe"), "--hidedashboard");
            info.WorkingDirectory = bin;
            info.CreateNoWindow = true;
            info.UseShellExecute = false;
            using (Process p = Process.Start(info))
            {
                if (p == null || !p.WaitForExit(6000)) log("SteamVR hide request timed out.");
                else log("SteamVR hide request returned " + p.ExitCode + ".");
            }
        }

        // Return true only on a stop request. Any runtime change invalidates the native tables.
        private static bool Watch(Snapshot state, int session, WaitHandle stop, Action<string> log)
        {
            if (!Registered(state.Bin) || !File.Exists(Path.Combine(state.Bin, "vrcmd.exe")))
                throw new InvalidOperationException("Check the registered SteamVR runtime and vrcmd.exe.");

            // Restrict library lookup to SteamVR's directory and Windows System32.
            IntPtr module = LoadLibraryEx(Path.Combine(state.Bin, "openvr_api.dll"), IntPtr.Zero, 0x900);
            if (module == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var init = Function<Init>(GetProcAddress(module, "VR_InitInternal"));
                var shutdown = Function<Shutdown>(GetProcAddress(module, "VR_ShutdownInternal"));
                var get = Function<GetInterface>(GetProcAddress(module, "VR_GetGenericInterface"));
                int error = 0;
                // VRApplication_Background (3) cannot start an inactive VR runtime.
                if (init(ref error, 3) == 0 || error != 0)
                    throw new InvalidOperationException("OpenVR background connection failed (" + error + ").");
                try
                {
                    var scene = Method<ScenePid>(get, "IVRApplications_008", 30); // GetCurrentSceneProcessId
                    var visible = Method<Visible>(get, "IVROverlay_028", 68); // IsDashboardVisible
                    log("Connected to SteamVR.");
                    int last = 0, attempts = 0;
                    while (!stop.WaitOne(0))
                    {
                        int id = Eligible(state, scene, visible);
                        if (id != last) { last = id; attempts = 0; }
                        if (id != 0 && attempts < 3)
                        {
                            if (stop.WaitOne(150)) return true;
                            Snapshot check = Scan(session);
                            if (!state.Matches(check)) return false;
                            if (Eligible(check, scene, visible) == id)
                            {
                                if (stop.WaitOne(0)) return true;
                                attempts++;
                                Hide(state.Bin, log);
                            }
                        }
                        if (stop.WaitOne(1000)) return true;
                        Snapshot fresh = Scan(session);
                        if (!state.Matches(fresh)) return false;
                        state = fresh;
                    }
                    return true;
                }
                finally { shutdown(); }
            }
            finally { FreeLibrary(module); }
        }

        internal static void Run(WaitHandle stop, Action<string> log)
        {
            if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException("Requires x64.");
            int session;
            using (Process current = Process.GetCurrentProcess()) session = current.SessionId;
            if (session == 0) return;
            string lastError = null;
            while (!stop.WaitOne(0))
            {
                int delay = 3000;
                try
                {
                    Snapshot state = Scan(session);
                    if (state != null && Watch(state, session, stop, log)) return;
                    lastError = null;
                }
                catch (Exception ex)
                {
                    // Framework exception text may contain a user profile path.
                    string reason = ex.GetType().Name;
                    if (reason != lastError) log("Paused. Retrying after " + reason + ".");
                    lastError = reason;
                    delay = 15000;
                }
                if (stop.WaitOne(delay)) return;
            }
        }

        // Offline checks. No process launch, runtime load or headset required.
        internal static void SelfTest()
        {
            var sample = new Snapshot { Server = 12, Compositor = 13, Bin = "SteamVR" };
            sample.Sims.Add(14);
            int changed = 14;
            if (!SimNames.Contains("iracingsim64dx11") || !SimNames.Contains("RRRE64") ||
                SimNames.Contains("iRacingLauncher64") || SimNames.Contains("RRREWebBrowser") ||
                Eligible(sample, () => 14, () => true) != 14 ||
                Eligible(sample, () => 14, () => false) != 0 ||
                Eligible(sample, () => 15, () => true) != 0 ||
                Eligible(sample, () => changed++, () => true) != 0 ||
                !sample.Matches(sample) || sample.Matches(null) ||
                sample.Matches(new Snapshot { Server = 12, Compositor = 16, Bin = "SteamVR" }))
                throw new InvalidOperationException("Sim scene checks failed.");
        }
    }
}
