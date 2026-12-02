using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BncKeyboardTester
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
#if SHOT
            if (args.Length >= 2 && args[0] == "--shot") { Shot(args[1]); return; }
#endif
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
#if SHOT
        // test harness: render frames headlessly to PNG files
        static void Shot(string prefix)
        {
            Fonts.Init(); var b = new Board(1920, 1080); double t = 0;
            Action<double> adv = secs => { for (double i = 0; i < secs; i += .016) { t += .016; b.Update(.016, t); } };
            Action<string> save = name => { using (var bmp = new Bitmap(1920, 1080)) using (var g = Graphics.FromImage(bmp)) { b.Render(g, t); bmp.Save(prefix + name + ".png"); } };
            adv(.5); save("0_idle");
            int[] codes = { 0x10, 0x11, 0x12, 0x1E, 0x1F, 0x39, 0x2A, 0x1C };
            foreach (var c in codes) { b.KeyDown(c, t); adv(.05); b.KeyUp(c); adv(.06); }
            b.KeyDown(0x10, t); adv(.05); b.KeyUp(0x10); adv(.1); b.KeyDown(0x10, t); adv(.05); b.KeyUp(0x10); adv(.1);
            b.KeyDown(0x2D, t); adv(.12); save("1_mid");
            adv(1.5); save("2_after");
            b.KeyDown(0x1F, t); adv(.05); b.KeyUp(0x1F);
            for (int i = 0; i < 9; i++) { b.KeyDown(0x13, t); adv(.05); b.KeyUp(0x13); adv(.08); }
            adv(1.5); save("3_heat");
            b.ResetNow(t); adv(2); save("4_reset");
        }
#endif
    }
}
