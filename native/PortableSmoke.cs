using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    // Test only against a fresh child process created by this harness.
    internal static class PortableSmoke
    {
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
                window.Shown += delegate { window.Activate(); field.Focus(); File.WriteAllText(Path.Combine(folder, "ready"), ""); timer.Start(); };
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
                using (var session = new NeoSession())
                using (var adapter = new PortableInput(session, delegate { }))
                using (var child = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--test-portable-host \"" + folder + "\"") {UseShellExecute = false}))
                {
                    var clock = Stopwatch.StartNew();
                    bool attempted = false, delivered = false;
                    string lastOutcome = "The fixture did not become ready.";
                    while (clock.ElapsedMilliseconds < 15000 && !child.HasExited)
                    {
                        Application.DoEvents();
                        if (!attempted && File.Exists(Path.Combine(folder, "ready")))
                        {
                            lastOutcome = adapter.TestArmAndType(child.Id);
                            attempted = lastOutcome == null;
                            if (!attempted && !lastOutcome.StartsWith("The fixture process was not", StringComparison.Ordinal))
                                throw new InvalidOperationException(lastOutcome);
                        }
                        string output = Path.Combine(folder, "output");
                        if (!delivered && File.Exists(output) && ReadOutput(output) == "人")
                        {
                            delivered = true;
                            File.WriteAllText(Path.Combine(folder, "password"), "");
                        }
                        if (delivered && File.Exists(Path.Combine(folder, "password-ready")))
                        {
                            string outcome = adapter.TestArmAndType(child.Id);
                            if (outcome == "The fixture process was not the native focus owner.")
                            {
                                lastOutcome = "The password fixture lost native focus before verification.";
                                System.Threading.Thread.Sleep(35);
                                continue;
                            }
                            if (outcome != "The fixture's focused element was not verified as an editable non-password UIA target.")
                                throw new InvalidOperationException("Password rejection not verified: " + (outcome ?? "accepted"));
                            File.WriteAllText(Path.Combine(folder, "stop"), "");
                            if (!child.WaitForExit(2000)) throw new InvalidOperationException("Fixture did not close.");
                            File.WriteAllText(report, "PASS: Unicode delivered directly to a separate standard Win32 text control. Password field rejected. Stroke commands supplied by the harness; physical hook events not tested.");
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
