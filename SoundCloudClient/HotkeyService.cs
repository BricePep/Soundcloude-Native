using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace SoundCloudClient
{
    public class HotkeyService : IDisposable
    {
        private IntPtr _hwnd;
        private HwndSource _source;
        private int _currentId = 0;
        private readonly Dictionary<int, Action> _actions = new();
        private readonly Dictionary<string, int> _actionToId = new();
        private bool _disposed;

        // Action names
        public const string PlayPause = "play_pause";
        public const string Next = "next";
        public const string Prev = "prev";
        public const string VolumeUp = "volume_up";
        public const string VolumeDown = "volume_down";
        public const string Mute = "mute";
        public const string Repeat = "repeat";

        // Current key bindings: action -> (Key, ModifierKeys)
        public Dictionary<string, HotkeyBinding> Bindings { get; } = new();

        public void Initialize(Window window)
        {
            _hwnd = new WindowInteropHelper(window).Handle;
            _source = HwndSource.FromHwnd(_hwnd);
            _source.AddHook(HwndHook);
        }

        public bool Register(string action, Key key, ModifierKeys modifiers, Action callback)
        {
            Unregister(action);

            var mod = Win32Modifiers(modifiers);
            var vk = KeyInterop.VirtualKeyFromKey(key);

            var id = ++_currentId;
            if (!RegisterHotKey(_hwnd, id, mod, vk))
                return false;

            _actions[id] = callback;
            _actionToId[action] = id;
            Bindings[action] = new HotkeyBinding(key, modifiers);
            return true;
        }

        public void Unregister(string action)
        {
            if (_actionToId.TryGetValue(action, out var id))
            {
                UnregisterHotKey(_hwnd, id);
                _actions.Remove(id);
                _actionToId.Remove(action);
                Bindings.Remove(action);
            }
        }

        public void UnregisterAll()
        {
            foreach (var kvp in _actionToId)
                UnregisterHotKey(_hwnd, kvp.Value);
            _actions.Clear();
            _actionToId.Clear();
            Bindings.Clear();
        }

        /// <summary>
        /// Re-registers all bindings (e.g. after window handle changes).
        /// </summary>
        public void ReRegisterAll(Dictionary<string, Action> callbacks)
        {
            var saved = new Dictionary<string, HotkeyBinding>(Bindings);
            UnregisterAll();
            foreach (var kvp in saved)
            {
                if (callbacks.TryGetValue(kvp.Key, out var cb))
                    Register(kvp.Key, kvp.Value.Key, kvp.Value.Modifiers, cb);
            }
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                var id = wParam.ToInt32();
                if (_actions.TryGetValue(id, out var action))
                {
                    Application.Current.Dispatcher.InvokeAsync(() => action());
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private static int Win32Modifiers(ModifierKeys mods)
        {
            int result = 0;
            if (mods.HasFlag(ModifierKeys.Alt)) result |= MOD_ALT;
            if (mods.HasFlag(ModifierKeys.Control)) result |= MOD_CONTROL;
            if (mods.HasFlag(ModifierKeys.Shift)) result |= MOD_SHIFT;
            if (mods.HasFlag(ModifierKeys.Windows)) result |= MOD_WIN;
            return result;
        }

        public static ModifierKeys FromWin32Modifiers(int mods)
        {
            var result = ModifierKeys.None;
            if ((mods & MOD_ALT) != 0) result |= ModifierKeys.Alt;
            if ((mods & MOD_CONTROL) != 0) result |= ModifierKeys.Control;
            if ((mods & MOD_SHIFT) != 0) result |= ModifierKeys.Shift;
            if ((mods & MOD_WIN) != 0) result |= ModifierKeys.Windows;
            return result;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                UnregisterAll();
                _source?.RemoveHook(HwndHook);
                _disposed = true;
            }
        }

        private const int WM_HOTKEY = 0x0312;
        private const int MOD_ALT = 0x0001;
        private const int MOD_CONTROL = 0x0002;
        private const int MOD_SHIFT = 0x0004;
        private const int MOD_WIN = 0x0008;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }

    public record HotkeyBinding(Key Key, ModifierKeys Modifiers)
    {
        public override string ToString()
        {
            var parts = new List<string>();
            if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
            if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
            if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
            if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
            parts.Add(KeyToString(Key));
            return string.Join(" + ", parts);
        }

        public static HotkeyBinding? Parse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            var parts = s.Split('+');
            var mods = ModifierKeys.None;
            Key key = Key.None;
            foreach (var p in parts)
            {
                var t = p.Trim();
                if (t.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) mods |= ModifierKeys.Control;
                else if (t.Equals("Alt", StringComparison.OrdinalIgnoreCase)) mods |= ModifierKeys.Alt;
                else if (t.Equals("Shift", StringComparison.OrdinalIgnoreCase)) mods |= ModifierKeys.Shift;
                else if (t.Equals("Win", StringComparison.OrdinalIgnoreCase)) mods |= ModifierKeys.Windows;
                else if (Enum.TryParse<Key>(t, out var k)) key = k;
            }
            if (key == Key.None) return null;
            return new HotkeyBinding(key, mods);
        }

        private static string KeyToString(Key key)
        {
            return key switch
            {
                Key.Space => "Space",
                Key.Return => "Enter",
                Key.Escape => "Esc",
                Key.PageUp => "PageUp",
                Key.PageDown => "PageDown",
                Key.OemTilde => "`",
                Key.OemMinus => "-",
                Key.OemPlus => "=",
                Key.OemOpenBrackets => "[",
                Key.OemCloseBrackets => "]",
                Key.OemPipe => "\\",
                Key.OemSemicolon => ";",
                Key.OemQuotes => "'",
                Key.OemComma => ",",
                Key.OemPeriod => ".",
                Key.OemQuestion => "/",
                _ => key.ToString()
            };
        }
    }
}
