using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    // Test only against a fresh child process created by this harness.
    internal static class PortableSmoke
    {
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);
        internal static int Host(string folder)
        {
            Application.EnableVisualStyles();
            using (var window = new Form {Text = "Neo direct input fixture", Width = 430, Height = 190, StartPosition = FormStartPosition.CenterScreen})
            using (var field = new TextBox {Width = 345, Location = new Point(24, 35)})
            using (var privateField = new TextBox {Width = 345, Location = new Point(24, 80), UseSystemPasswordChar = true})
            using (var timer = new Timer {Interval = 100})
            {
                window.Controls.Add(field);
                window.Controls.Add(privateField);
                field.TextChanged += delegate { File.WriteAllText(Path.Combine(folder, "output"), field.Text); };
                privateField.TextChanged += delegate { File.WriteAllText(Path.Combine(folder, "password-changed"), ""); };
                bool switched = false;
                timer.Tick += delegate {
                    if (File.Exists(Path.Combine(folder, "stop"))) window.Close();
                    else if (!switched && File.Exists(Path.Combine(folder, "password")))
                    {
                        switched = true;
                        privateField.Focus();
                        File.WriteAllText(Path.Combine(folder, "password-ready"), "");
                    }
                };
                window.Shown += delegate
                {
                    window.Activate();
                    field.Focus();
                    int parent;
                    var parentFile = Path.Combine(folder, "parent-pid");
                    if (File.Exists(parentFile) && int.TryParse(File.ReadAllText(parentFile), out parent))
                        AllowSetForegroundWindow(parent);
                    File.WriteAllText(Path.Combine(folder, "ready"), "");
                    timer.Start();
                };
                Application.Run(window);
            }
            return 0;
        }

        internal static int Run(string report)
        {
            string folder = Path.Combine(Path.GetTempPath(), "neo-portable-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Application.EnableVisualStyles();
                using (var current = Process.GetCurrentProcess())
                    File.WriteAllText(Path.Combine(folder, "parent-pid"), current.Id.ToString());
                using (var process = Process.GetCurrentProcess())
                using (var session = new NeoSession(false, false, folder, preferencesReadOnly: true))
                using (var adapter = new PortableInput(session, delegate { }))
                using (var child = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--test-portable-host \"" + folder + "\"") {UseShellExecute = false}))
                {
                    var clock = Stopwatch.StartNew();
                    bool attempted = false, delivered = false;
                    long startedAt = 0, deliveryMilliseconds = 0, editableMicroseconds = 0;
                    string lastOutcome = "The fixture did not become ready.";
                    while (clock.ElapsedMilliseconds < 15000 && !child.HasExited)
                    {
                        Application.DoEvents();
                        if (!attempted && File.Exists(Path.Combine(folder, "ready")))
                        {
                            startedAt = clock.ElapsedMilliseconds;
                            lastOutcome = adapter.TestArmAndType(child.Id, out editableMicroseconds);
                            attempted = lastOutcome == null;
                            if (!attempted && !lastOutcome.StartsWith("The fixture process was not", StringComparison.Ordinal) &&
                                !lastOutcome.StartsWith("No foreground GUI thread", StringComparison.Ordinal))
                                throw new InvalidOperationException(lastOutcome);
                        }
                        string output = Path.Combine(folder, "output");
                        if (!delivered && File.Exists(output) && ReadOutput(output) == "人")
                        {
                            delivered = true;
                            deliveryMilliseconds = clock.ElapsedMilliseconds - startedAt;
                            adapter.TestComposeLifecycle(child.Id);
                            File.WriteAllText(Path.Combine(folder, "password"), "");
                        }
                        if (delivered && File.Exists(Path.Combine(folder, "password-ready")))
                        {
                            long passwordMicroseconds;
                            string outcome = adapter.TestArmAndType(child.Id, out passwordMicroseconds);
                            if (outcome == "The fixture process was not the native focus owner." ||
                                outcome == "No foreground GUI thread and focused HWND available.")
                            {
                                lastOutcome = "The password fixture lost native focus before verification.";
                                System.Threading.Thread.Sleep(35);
                                continue;
                            }
                            if (outcome != "UIA fixture result: Password")
                                throw new InvalidOperationException("Password rejection not verified: " + (outcome ?? "accepted"));
                            File.WriteAllText(Path.Combine(folder, "stop"), "");
                            if (!child.WaitForExit(2000)) throw new InvalidOperationException("Fixture did not close.");
                            if (File.Exists(Path.Combine(folder, "password-changed")))
                                throw new InvalidOperationException("The fixture password control changed.");
                            process.Refresh();
                            File.WriteAllLines(report, new[] {
                                "PASS: Unicode delivered directly to a separate WinForms TextBox backed by a Win32 control.",
                                "PASS: UIA identified the password field and its contents remained empty.",
                                "PASS: Smart Compose detached Direct, took local focus, then returned focus to the fixture on cancellation.",
                                "Synthetic stroke commands bypassed the physical hook callback.",
                                "Editable UIA query (us): " + editableMicroseconds,
                                "Password UIA query (us): " + passwordMicroseconds,
                                "Arm, strokes and host receipt observation (ms, includes 35 ms polling): " + deliveryMilliseconds,
                                "Adapter working set (bytes): " + process.WorkingSet64,
                                "Adapter private bytes: " + process.PrivateMemorySize64,
                                "Adapter cumulative CPU (ms): " + process.TotalProcessorTime.TotalMilliseconds
                            });
                            return 0;
                        }
                        System.Threading.Thread.Sleep(35);
                    }
                    File.WriteAllText(Path.Combine(folder, "stop"), "");
                    child.WaitForExit(2000);
                    throw new InvalidOperationException(lastOutcome ?? "No verified direct submission in the fixture.");
                }
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(folder, "stop"), "");
                File.WriteAllText(report, "NOT VERIFIED: " + ex.Message);
                return 1;
            }
        }

        private static string ReadOutput(string path)
        {
            // TextChanged can still be writing the fixture's result. The caller checks the full value on every poll.
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }
    }
}
