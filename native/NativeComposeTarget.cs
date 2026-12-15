using System;
using System.Runtime.InteropServices;
using System.Text;

namespace T9StrokeNeo
{
    // Standard Unicode Win32 Edit controls expose both a concrete HWND and selection operations.
    // Browser, document, game and custom controls continue to use explicit clipboard confirmation.
    internal static class NativeComposeTarget
    {
        private const uint GetSelection = 0x00B0, GetPasswordChar = 0x00D2, ReplaceSelection = 0x00C2;
        private const uint GetTextLength = 0x000E;
        private const int EditStyle = 0x0020 | 0x0800 | 0x2000; // password, read-only, numeric
        private const uint SendFlags = 0x0001 | 0x0002 | 0x0020; // block, abort-if-hung, error-on-exit

        internal static bool IsWritable(IntPtr field)
        {
            var name = new StringBuilder(32);
            return field != IntPtr.Zero && IsWindowUnicode(field) && IsWindowVisible(field) && IsWindowEnabled(field) &&
                GetClassName(field, name, name.Capacity) > 0 && name.ToString() == "Edit" &&
                (GetWindowLong(field, -16) & EditStyle) == 0;
        }

        internal static bool TryInsert(IntPtr field, string text, Func<bool> stillFocused)
        {
            IntPtr password;
            int before, start, end;
            if (string.IsNullOrEmpty(text) || text.IndexOf('\0') >= 0 || !stillFocused() ||
                !IsWritable(field) || !Read(field, GetPasswordChar, out password) || password != IntPtr.Zero ||
                !ReadSelection(field, out before, out start, out end) || !stillFocused() || !IsWritable(field))
                return false;

            // EM_REPLACESEL has no result value. Confirm the resulting length and collapsed selection,
            // and keep the draft if the host times out or changes/truncates the edit.
            IntPtr ignored;
            if (SendText(field, ReplaceSelection, new IntPtr(1), text, SendFlags, 120, out ignored) == IntPtr.Zero ||
                !stillFocused()) return false;
            int after, caret, selectionEnd;
            return ReadSelection(field, out after, out caret, out selectionEnd) && stillFocused() &&
                after == before - (end - start) + text.Length && caret == start + text.Length && caret == selectionEnd;
        }

        private static bool ReadSelection(IntPtr field, out int length, out int start, out int end)
        {
            IntPtr size, selection;
            start = end = length = 0;
            if (!Read(field, GetTextLength, out size) || !Read(field, GetSelection, out selection) ||
                size.ToInt64() < 0 || size.ToInt64() > ushort.MaxValue || unchecked((int)selection.ToInt64()) == -1) return false;
            int packed = unchecked((int)selection.ToInt64());
            length = size.ToInt32();
            start = packed & 0xffff;
            end = (int)((uint)packed >> 16);
            return start <= end && end <= length;
        }

        private static bool Read(IntPtr field, uint message, out IntPtr result)
        {
            return SendMessageTimeout(field, message, IntPtr.Zero, IntPtr.Zero, SendFlags, 120, out result) != IntPtr.Zero;
        }

        [DllImport("user32.dll")] private static extern bool IsWindowUnicode(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr field, uint message, IntPtr wParam, IntPtr lParam,
            uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendText(IntPtr field, uint message, IntPtr wParam, string text,
            uint flags, uint timeout, out IntPtr result);
    }
}
