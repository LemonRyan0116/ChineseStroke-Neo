using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    // Instrumented and sampled on the WinForms thread. Values are counts, enums and time only.
    internal sealed class RuntimeDiagnostics : IDisposable
    {
        internal enum Counter
        {
            HookCallbacks, HookAttaches, HookAttachFailures, HookDetaches,
            FocusChecks, FocusRejected, UiaChecks, UiaRejected,
            PopupShows, PopupHides, PopupPaints, PopupMoves, WorkCacheEvictions,
            Searches, Commits, SendFailures, QueueFailures, StaleActions, EmptyDigitFallbacks, NativeArmRejected, InputActions
        }

        internal enum HostCategory { Unspecified, Browser, Office, Editor, Messaging, Game, Other }
        private enum Reason { Start, Tick, Mode, InputAnomaly, MemoryHigh, MemoryAfter, MemoryRecovered, Stop, Exit }
        private const int Capacity = 512 * 1024;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private static readonly string Header =
            "utc,run,reason,mode,storage,learning,host_category,threshold_bytes,working_set_bytes,private_bytes," +
            "managed_estimate_bytes,cpu_total_ms,cpu_one_core_percent,handles,threads,gdi,user,gc0,gc1,gc2," +
            "learned_words,contexts,context_pairs,learning_evictions,work_cache_entries,search_total_us,search_max_us," +
            string.Join(",", Enum.GetNames(typeof(Counter))) +
            ",uia_total_us,uia_max_us,input_action_total_us,input_action_max_us," +
            string.Join(",", Enum.GetNames(typeof(PortableInput.EditableResult)).Select(name => "UiaResult" + name)) +
            ",build_commit,session_id";
        private static readonly string BuildCommit = ReadBuildCommit();
        private static readonly string SessionId = Guid.NewGuid().ToString("N");
        private static RuntimeDiagnostics active;
        private readonly string directory;
        private readonly long threshold;
        private readonly long[] counters = new long[Enum.GetValues(typeof(Counter)).Length];
        private readonly long[] editableResults = new long[Enum.GetValues(typeof(PortableInput.EditableResult)).Length];
        private readonly Guid run = Guid.NewGuid();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Process process = Process.GetCurrentProcess();
        private readonly Timer timer = new Timer {Interval = 1000};
        private readonly Func<string> mode;
        private readonly Func<int> cache;
        private readonly NeoSession session;
        private long searchTicks, maxSearchTicks, next, previousTime = -1;
        private long uiaTicks, maxUiaTicks, inputTicks, maxInputTicks;
        private double previousCpu;
        private int followUps;
        private bool high, anomaly, running;
        private string lastState;
        private HostCategory category;
        private FileStream lease;
        internal event Action Stopped;

        internal RuntimeDiagnostics(NeoSession session, Func<string> mode, Func<int> cache)
            : this(session, mode, cache, EvidenceDirectory("runtime"), ReadThreshold()) { }

        private RuntimeDiagnostics(NeoSession session, Func<string> mode, Func<int> cache, string path, long threshold)
        {
            this.session = session;
            this.mode = mode;
            this.cache = cache;
            this.threshold = threshold;
            directory = path;
            timer.Tick += delegate { Poll(); };
        }

        private static string ReadBuildCommit()
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("BuildCommit"))
            using (var reader = new StreamReader(resource, Encoding.ASCII))
                return reader.ReadToEnd();
        }

        private static string EvidenceDirectory(string name)
        {
            var build = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            var workspace = build.Parent == null ? null : build.Parent.Parent;
            if (workspace != null && build.Parent.Name == "builds" &&
                File.Exists(Path.Combine(workspace.FullName, "WORKSPACE.md")))
                return Path.Combine(workspace.FullName, "evidence", "neo-diag-001", name, BuildCommit);
            // An extracted diagnostics bundle can record beside its own executable.
            return Path.Combine(build.FullName, "diagnostics", name, BuildCommit);
        }

        private static long ReadThreshold()
        {
            int megabytes;
            if (!int.TryParse(Environment.GetEnvironmentVariable("NEO_DIAG_PRIVATE_MIB"), out megabytes) ||
                megabytes < 1 || megabytes > 32768) megabytes = 256;
            return megabytes * 1048576L;
        }

        internal bool Start()
        {
            try
            {
                Directory.CreateDirectory(directory);
                lease = new FileStream(Path.Combine(directory, "monitor.lock"), FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None);
                running = true;
                active = this;
                Capture(Reason.Start);
                next = clock.ElapsedMilliseconds + (followUps > 0 ? 5000 : 15000);
                timer.Start();
                return true;
            }
            catch (IOException) { End(); return false; }
            catch (UnauthorizedAccessException) { End(); return false; }
            catch (System.ComponentModel.Win32Exception) { End(); return false; }
            catch (InvalidOperationException) { End(); return false; }
        }

        internal static void Count(Counter counter)
        {
            var sender = active;
            if (sender != null) sender.counters[(int)counter]++;
        }

        internal static void InputAnomaly(Counter counter)
        {
            var sender = active;
            if (sender == null) return;
            sender.counters[(int)counter]++;
            sender.anomaly = true;
        }

        internal static long MeasureStart() { return active == null ? 0 : Stopwatch.GetTimestamp(); }

        internal static void SearchFinished(long start)
        {
            var sender = active;
            if (sender == null || start == 0) return;
            long duration = Stopwatch.GetTimestamp() - start;
            sender.counters[(int)Counter.Searches]++;
            sender.searchTicks += duration;
            sender.maxSearchTicks = Math.Max(sender.maxSearchTicks, duration);
        }

        internal static void UiaFinished(long start, PortableInput.EditableResult result)
        {
            var sender = active;
            if (sender == null || start == 0) return;
            long duration = Stopwatch.GetTimestamp() - start;
            sender.counters[(int)Counter.UiaChecks]++;
            if (result != PortableInput.EditableResult.Allowed) sender.counters[(int)Counter.UiaRejected]++;
            sender.editableResults[(int)result]++;
            sender.uiaTicks += duration;
            sender.maxUiaTicks = Math.Max(sender.maxUiaTicks, duration);
        }

        internal static void InputFinished(long start)
        {
            var sender = active;
            if (sender == null || start == 0) return;
            long duration = Stopwatch.GetTimestamp() - start;
            sender.counters[(int)Counter.InputActions]++;
            sender.inputTicks += duration;
            sender.maxInputTicks = Math.Max(sender.maxInputTicks, duration);
        }

        internal void SetHost(HostCategory value)
        {
            category = value;
            ModeChanged();
        }

        private string State()
        {
            return mode() + "," + session.DiagnosticSettingsMode + "," + session.DiagnosticLearningMode + "," + category;
        }

        internal void ModeChanged()
        {
            if (running && State() != lastState) WriteSafely(Reason.Mode);
        }

        private void Poll()
        {
            if (anomaly)
            {
                anomaly = false;
                WriteSafely(Reason.InputAnomaly);
            }
            ModeChanged();
            if (running && clock.ElapsedMilliseconds >= next)
            {
                Reason reason = followUps > 0 ? Reason.MemoryAfter : Reason.Tick;
                if (followUps > 0) followUps--;
                WriteSafely(reason);
                next = clock.ElapsedMilliseconds + (followUps > 0 ? 5000 : 15000);
            }
        }

        private void WriteSafely(Reason reason)
        {
            try { Capture(reason); }
            catch (IOException) { End(); }
            catch (UnauthorizedAccessException) { End(); }
            catch (InvalidOperationException) { End(); }
            catch (System.ComponentModel.Win32Exception) { End(); }
        }

        private void Capture(Reason reason)
        {
            process.Refresh();
            long now = clock.ElapsedMilliseconds;
            double cpu = process.TotalProcessorTime.TotalMilliseconds;
            bool sampleCpu = previousTime >= 0 && now - previousTime >= 250;
            string percent = sampleCpu
                ? ((cpu - previousCpu) * 100 / (now - previousTime)).ToString("F2", Invariant)
                : "";
            long privateBytes = process.PrivateMemorySize64;
            bool crossed = !high && privateBytes >= threshold;
            bool recovered = high && privateBytes < threshold - Math.Min(threshold / 10, 16 * 1048576L);
            lastState = State();
            string line = string.Join(",", Array.ConvertAll(new object[] {
                DateTime.UtcNow.ToString("o", Invariant), run.ToString("N"), reason, lastState, threshold,
                process.WorkingSet64, privateBytes, GC.GetTotalMemory(false), cpu, percent,
                process.HandleCount, process.Threads.Count, GetGuiResources(process.Handle, 0),
                GetGuiResources(process.Handle, 1), GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2),
                session.DiagnosticLearnedWords, session.DiagnosticContexts, session.DiagnosticContextPairs,
                session.DiagnosticLearningEvictions, cache(), TicksToMicroseconds(searchTicks),
                TicksToMicroseconds(maxSearchTicks)
            }, value => Convert.ToString(value, Invariant))) + "," +
                string.Join(",", counters.Concat(new[] {
                    TicksToMicroseconds(uiaTicks), TicksToMicroseconds(maxUiaTicks),
                    TicksToMicroseconds(inputTicks), TicksToMicroseconds(maxInputTicks)
                }).Concat(editableResults).Select(value => value.ToString(Invariant))) + "," + BuildCommit + "," + SessionId;
            Append(line);
            if (crossed || recovered)
            {
                Append(line.Replace("," + reason + ",", "," + (crossed ? Reason.MemoryHigh : Reason.MemoryRecovered) + ","));
                high = crossed;
                followUps = crossed ? 2 : 0;
                if (crossed) next = now + 5000;
            }
            if (previousTime < 0 || sampleCpu)
            {
                previousTime = now;
                previousCpu = cpu;
            }
        }

        private static long TicksToMicroseconds(long ticks) { return (long)(ticks * (1000000.0 / Stopwatch.Frequency)); }

        private void Append(string line)
        {
            string current = Path.Combine(directory, "runtime.csv");
            string previous = Path.Combine(directory, "runtime.previous.csv");
            var existing = new FileInfo(current);
            if (existing.Exists && existing.Length + Encoding.UTF8.GetByteCount(line) + 2 > Capacity)
            {
                File.Delete(previous);
                File.Move(current, previous);
            }
            using (var stream = new FileStream(current, FileMode.Append, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                if (stream.Length == 0) writer.WriteLine(Header);
                writer.WriteLine(line);
            }
        }

        internal void Stop() { Finish(Reason.Stop); }

        private void Finish(Reason reason)
        {
            if (!running) return;
            WriteSafely(reason);
            End();
        }

        private void End()
        {
            running = false;
            timer.Stop();
            if (active == this) active = null;
            if (lease != null) { lease.Dispose(); lease = null; }
            if (Stopped != null) Stopped();
        }

        public void Dispose()
        {
            Finish(Reason.Exit);
            timer.Dispose();
            process.Dispose();
        }

        internal static int Smoke()
        {
            string directory = EvidenceDirectory("smoke");
            using (var session = new NeoSession(false, true, directory, true))
            using (var diag = new RuntimeDiagnostics(session, () => "Paused", () => 0, directory, 1048576))
            {
                if (!diag.Start()) return 1;
                try
                {
                    // Bounded ring exercise without creating or sending any real or synthetic key events.
                    diag.SetHost(HostCategory.Editor);
                    Count(Counter.HookAttaches);
                    long stamp = MeasureStart();
                    session.PortableCandidates("oj", "");
                    SearchFinished(stamp);
                    session.LearnCommit("", "人");
                    session.LearnCommit("人", "民");
                    InputAnomaly(Counter.SendFailures);
                    diag.Poll();
                    diag.Capture(Reason.MemoryAfter);
                    string current = Path.Combine(directory, "runtime.csv");
                    File.WriteAllLines(Path.Combine(directory, "sample.csv"),
                        new[] {Header}.Concat(File.ReadLines(current).Skip(1).Where(record =>
                            record.Contains("," + diag.run.ToString("N") + ","))));
                    string row = File.ReadLines(current).Last();
                    long started = Stopwatch.GetTimestamp();
                    for (int i = 0; i < 4000; i++) diag.Append(row);
                    File.WriteAllText(Path.Combine(directory, "rotation-us.txt"),
                        TicksToMicroseconds(Stopwatch.GetTimestamp() - started).ToString(Invariant));
                    diag.Stop();
                    long length = new FileInfo(current).Length;
                    Count(Counter.HookAttaches);
                    diag.Poll();
                    bool metadata = File.ReadLines(current).Skip(1).All(record =>
                        record.EndsWith("," + BuildCommit + "," + SessionId, StringComparison.Ordinal));
                    return metadata && File.Exists(Path.Combine(directory, "runtime.previous.csv")) &&
                        new FileInfo(current).Length == length ? 0 : 1;
                }
                finally { diag.Stop(); }
            }
        }

        [DllImport("user32.dll")] private static extern uint GetGuiResources(IntPtr process, uint flags);
    }
}
