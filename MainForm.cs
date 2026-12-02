using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BncKeyboardTester
{
    /// <summary>Borderless, always-on-top, fullscreen window. A low-level keyboard hook keeps
    /// Windows key / Caps Lock / Alt+Tab etc. inside the app while it is the foreground window.</summary>
    public sealed class MainForm : Form
    {
        readonly Board board; readonly Timer timer = new Timer(); readonly Stopwatch sw = Stopwatch.StartNew(); double last;
        delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);
        LowLevelProc proc; IntPtr hook = IntPtr.Zero;

        public MainForm()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.Bounds; TopMost = true; BackColor = Color.Black; Text = "BNC Laptop & Computers - Keyboard Tester";
            Fonts.Init(); board = new Board(ClientSize.Width, ClientSize.Height);
            timer.Interval = 8; timer.Tick += Tick; timer.Start();
        }

        void Tick(object s, EventArgs e)
        {
            double now = sw.Elapsed.TotalSeconds, dt = Math.Min(.1, now - last); last = now;
            board.Update(dt, now);
            if (board.ExitRequested) { Quit(); return; }
            if (board.NeedsFull(now)) Invalidate(); else Invalidate(Rectangle.Round(board.KnobArea));
        }
        void Quit() { Unhook(); timer.Stop(); Application.Exit(); Environment.Exit(0); }

        protected override void OnPaint(PaintEventArgs e) { board.Render(e.Graphics, sw.Elapsed.TotalSeconds); }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hk = board.InKnob(e.X, e.Y), hx = board.InX(e.X, e.Y);
            if (hk != board.HoverKnob || hx != board.HoverX) { board.HoverKnob = hk; board.HoverX = hx; Cursor = (hk || hx) ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (board.InX(e.X, e.Y)) { Quit(); return; }
            if (board.InKnob(e.X, e.Y)) board.KnobDown(sw.Elapsed.TotalSeconds);
        }
        protected override void OnMouseUp(MouseEventArgs e) { board.KnobUp(); }

        // ---------------- keyboard hook ----------------
        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); Hook(); }
        protected override void OnFormClosed(FormClosedEventArgs e) { Unhook(); base.OnFormClosed(e); }

        void Hook()
        {
            try
            {
                proc = HookProc;
                hook = SetWindowsHookEx(13, proc, GetModuleHandle(Process.GetCurrentProcess().MainModule.ModuleName), 0);
            }
            catch { hook = IntPtr.Zero; }
        }
        void Unhook() { if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }

        IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && GetForegroundWindow() == Handle)
            {
                var s = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                if ((s.flags & 0x10) == 0)                              // ignore injected keys
                {
                    bool up = (s.flags & 0x80) != 0, ext = (s.flags & 1) != 0;
                    int code = (int)s.scanCode | (ext ? 0x100 : 0);
                    try { if (up) board.KeyUp(code); else board.KeyDown(code, sw.Elapsed.TotalSeconds); } catch { }
                    return (IntPtr)1;                                   // swallow: Start menu / Caps Lock / Alt+Tab never fire
                }
            }
            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, LowLevelProc cb, IntPtr hMod, uint threadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] static extern IntPtr GetModuleHandle(string name);
    }
}
