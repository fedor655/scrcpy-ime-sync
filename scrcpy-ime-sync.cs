// scrcpy-ime-sync.cs — Windows-to-Android Gboard layout sync for scrcpy --keyboard=uhid
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ScrcpyImeSync
{
    internal static class Program
    {
        private const string SubtypeRussian = "-1807566855";
        private const string SubtypeEnglish = "-1097284911";
        private const int PrimaryLangRussian = 0x19;
        private const int PollIntervalMs = 50;
        private const int StartupGraceMs = 15000;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        private static string ResolveAdbPath()
        {
            string envAdb = Environment.GetEnvironmentVariable("ADB");
            if (!string.IsNullOrEmpty(envAdb) && File.Exists(envAdb))
            {
                return envAdb;
            }

            string sdkAdb = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Android\Sdk\platform-tools\adb.exe"
            );
            if (File.Exists(sdkAdb))
            {
                return sdkAdb;
            }

            string localAdb = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "adb.exe");
            if (File.Exists(localAdb))
            {
                return localAdb;
            }

            return "adb.exe";
        }

        private static Process StartAdbShell(string adbPath)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = adbPath,
                    Arguments = "shell",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                var proc = new Process { StartInfo = psi };
                proc.OutputDataReceived += delegate { };
                proc.ErrorDataReceived += delegate { };
                if (!proc.Start())
                {
                    return null;
                }
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                return proc;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsScrcpyProcessRunning()
        {
            Process[] procs = Process.GetProcessesByName("scrcpy");
            bool running = procs.Length > 0;
            foreach (Process p in procs)
            {
                p.Dispose();
            }
            return running;
        }

        private static bool IsScrcpyPid(uint pid)
        {
            if (pid == 0)
            {
                return false;
            }
            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return string.Equals(p.ProcessName, "scrcpy", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        private static string GetTargetSubtypeForThread(uint tid)
        {
            IntPtr hkl = GetKeyboardLayout(tid);
            int langId = unchecked((ushort)(hkl.ToInt64() & 0xFFFF));
            int primaryLang = langId & 0x3FF;
            return primaryLang == PrimaryLangRussian ? SubtypeRussian : SubtypeEnglish;
        }

        [STAThread]
        private static int Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\scrcpy-ime-sync", out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                string adbPath = ResolveAdbPath();
                Process adbShell = null;
                string lastPushedSubtype = null;
                DateTime startTime = DateTime.UtcNow;
                bool sawScrcpy = false;
                DateTime lastAdbAttempt = DateTime.MinValue;

                try
                {
                    while (true)
                    {
                        bool scrcpyAlive = IsScrcpyProcessRunning();
                        if (scrcpyAlive)
                        {
                            sawScrcpy = true;
                        }
                        else if (sawScrcpy || (DateTime.UtcNow - startTime).TotalMilliseconds > StartupGraceMs)
                        {
                            break;
                        }

                        if ((adbShell == null || adbShell.HasExited) &&
                            (DateTime.UtcNow - lastAdbAttempt).TotalSeconds >= 2.0)
                        {
                            if (adbShell != null)
                            {
                                adbShell.Dispose();
                                adbShell = null;
                            }
                            lastAdbAttempt = DateTime.UtcNow;
                            adbShell = StartAdbShell(adbPath);
                            lastPushedSubtype = null;
                        }

                        IntPtr fg = GetForegroundWindow();
                        if (fg != IntPtr.Zero)
                        {
                            uint pid;
                            uint tid = GetWindowThreadProcessId(fg, out pid);
                            if (IsScrcpyPid(pid))
                            {
                                string targetSubtype = GetTargetSubtypeForThread(tid);
                                if (!string.Equals(targetSubtype, lastPushedSubtype, StringComparison.Ordinal))
                                {
                                    if (adbShell != null && !adbShell.HasExited)
                                    {
                                        try
                                        {
                                            adbShell.StandardInput.WriteLine(
                                                "settings put secure selected_input_method_subtype " + targetSubtype
                                            );
                                            adbShell.StandardInput.Flush();
                                            lastPushedSubtype = targetSubtype;
                                        }
                                        catch
                                        {
                                            lastPushedSubtype = null;
                                        }
                                    }
                                }
                            }
                        }

                        Thread.Sleep(PollIntervalMs);
                    }
                }
                finally
                {
                    if (adbShell != null)
                    {
                        try
                        {
                            if (!adbShell.HasExited)
                            {
                                adbShell.StandardInput.WriteLine("exit");
                                adbShell.StandardInput.Flush();
                                if (!adbShell.WaitForExit(500))
                                {
                                    adbShell.Kill();
                                }
                            }
                        }
                        catch
                        {
                        }
                        adbShell.Dispose();
                    }
                }
            }
            return 0;
        }
    }
}
