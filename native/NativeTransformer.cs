using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace T9StrokeNeo
{
    internal sealed class NativeTransformer : IDisposable
    {
        private const int ContextLength = 64;
        private const int VocabularySize = 8192;
        private const uint SearchDllDirectoryAndSystem32 = 0x00000100 | 0x00000800;

        [DllImport("kernel32.dll", EntryPoint = "LoadLibraryExW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr LoadModule(string path, IntPtr reserved, uint flags);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern bool FreeLibrary(IntPtr module);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, [MarshalAs(UnmanagedType.LPStr)] string name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate IntPtr Open([MarshalAs(UnmanagedType.LPWStr)] string model);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int Run(IntPtr model, [In] long[] tokens, int count, [Out] float[] logits, int size);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void Close(IntPtr model);

        private readonly Dictionary<string, int> ids;
        private readonly float[] logits = new float[VocabularySize];
        private readonly Run run;
        private readonly Close close;
        private IntPtr module, handle;
        internal bool IsAvailable { get { return handle != IntPtr.Zero; } }
        internal int InferenceCalls { get; private set; }

        private NativeTransformer(IntPtr module, IntPtr handle, Run run, Close close, Dictionary<string, int> ids)
        {
            this.module = module;
            this.handle = handle;
            this.run = run;
            this.close = close;
            this.ids = ids;
        }

        internal static NativeTransformer TryLoad(out string status)
        {
            var assembly = Assembly.GetExecutingAssembly();
            status = "需要 x64";
            if (!Environment.Is64BitProcess) return null;
            string directory = Path.Combine(Path.GetDirectoryName(assembly.Location), "transformer");
            string model = Path.Combine(directory, "Neo.Transformer.onnx");
            IntPtr module = IntPtr.Zero, handle = IntPtr.Zero;
            Close close = null;
            try
            {
                using (var manifest = assembly.GetManifestResourceStream("TransformerHash"))
                {
                    status = manifest == null ? "建置沒有模型指紋" : "找不到 Transformer 模型檔案";
                    if (manifest == null || !File.Exists(model)) return null;
                    status = "模型檔案無法讀取或指紋不符";
                    using (var digest = SHA256.Create())
                    using (var identity = new StreamReader(manifest, Encoding.ASCII))
                    using (var file = new FileStream(model, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        if (file.Length == 0 || file.Length > 32 * 1024 * 1024 ||
                            BitConverter.ToString(digest.ComputeHash(file)).Replace("-", "").ToLowerInvariant() != identity.ReadToEnd())
                            return null;
                        status = "Transformer 字元表不相容";
                        var ids = ReadVocabulary(assembly);
                        status = "Transformer DLL 或相依元件無法載入";
                        module = LoadModule(Path.Combine(directory, "Neo.Transformer.dll"), IntPtr.Zero,
                            SearchDllDirectoryAndSystem32);
                        if (module == IntPtr.Zero) return null;
                        var run = (Run)Export(module, "NeoTransformerRun", typeof(Run));
                        close = (Close)Export(module, "NeoTransformerClose", typeof(Close));
                        var open = (Open)Export(module, "NeoTransformerOpen", typeof(Open));
                        status = "無法建立 Transformer 推理工作階段";
                        handle = open(model);
                        if (handle == IntPtr.Zero) return null;
                        var ready = new NativeTransformer(module, handle, run, close, ids);
                        module = handle = IntPtr.Zero;
                        status = "已載入";
                        return ready;
                    }
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (InvalidDataException) { return null; }
            catch (DecoderFallbackException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
            finally
            {
                if (handle != IntPtr.Zero && close != null) close(handle);
                if (module != IntPtr.Zero) FreeLibrary(module);
            }
        }

        private static Delegate Export(IntPtr module, string name, Type type)
        {
            IntPtr address = GetProcAddress(module, name);
            if (address == IntPtr.Zero) throw new EntryPointNotFoundException(name);
            return Marshal.GetDelegateForFunctionPointer(address, type);
        }

        private static Dictionary<string, int> ReadVocabulary(Assembly assembly)
        {
            var ids = new Dictionary<string, int>(VocabularySize, StringComparer.Ordinal);
            using (var stream = assembly.GetManifestResourceStream("TransformerVocabulary"))
            {
                if (stream == null || stream.Length > 128 * 1024) throw new InvalidDataException("Transformer vocabulary");
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    foreach (var special in new[] {"<pad>", "<unk>", "<bos>", "<eos>"})
                        if (reader.ReadLine() != special) throw new InvalidDataException("Transformer special token");
                    for (int i = 4; i < VocabularySize; i++)
                    {
                        string token = reader.ReadLine();
                        if (token == null || (token.Length != 1 && !((token.Length == 2) && char.IsSurrogatePair(token, 0))) ||
                            ids.ContainsKey(token)) throw new InvalidDataException("Transformer token");
                        ids.Add(token, i);
                    }
                    if (reader.ReadLine() != null) throw new InvalidDataException("Transformer vocabulary size");
                }
            }
            return ids;
        }

        // Runs on the committing thread. The caller applies results before processing the next key.
        internal string[] Rerank(string[] offers, string[] context, bool protectCantonese)
        {
            if (handle == IntPtr.Zero) return offers;
            var slots = new List<int>(8);
            var candidates = new List<int>(8);
            int protectedSlots = protectCantonese ? 2 : 0;
            double weight = protectCantonese ? 0.35 : 1.0;
            for (int i = protectedSlots; i < Math.Min(offers.Length, 8); i++)
            {
                int token;
                if (!ids.TryGetValue(offers[i], out token)) continue;
                slots.Add(i);
                candidates.Add(token);
            }
            if (slots.Count < 2) return offers;
            var tokens = Encode(string.Concat(context));
            if (run(handle, tokens, tokens.Length, logits, logits.Length) == 0)
            {
                Dispose();
                return offers;
            }
            InferenceCalls++;
            var ranks = new double[candidates.Count];
            int rank = 0;
            foreach (int index in Enumerable.Range(0, candidates.Count)
                .OrderByDescending(i => logits[candidates[i]]).ThenBy(i => candidates[i]))
                ranks[index] = weight / (25 + rank++);
            var sorted = Enumerable.Range(0, candidates.Count)
                .OrderByDescending(i => 1.0 / (25 + i) + ranks[i]).ToArray();
            var result = (string[])offers.Clone();
            for (int i = 0; i < slots.Count; i++) result[slots[i]] = offers[slots[sorted[i]]];
            return result;
        }

        private long[] Encode(string text)
        {
            var reversed = new List<long>(ContextLength);
            for (int end = text.Length; end > 0 && reversed.Count < ContextLength;)
            {
                int start = end - 1;
                if (start > 0 && char.IsSurrogatePair(text, start - 1)) start--;
                int id;
                reversed.Add(ids.TryGetValue(text.Substring(start, end - start), out id) ? id : 1);
                end = start;
            }
            if (reversed.Count < ContextLength) reversed.Add(2);
            reversed.Reverse();
            return reversed.ToArray();
        }

        public void Dispose()
        {
            if (handle == IntPtr.Zero) return;
            close(handle);
            handle = IntPtr.Zero;
            FreeLibrary(module);
            module = IntPtr.Zero;
        }
    }
}
