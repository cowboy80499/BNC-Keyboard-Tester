using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace BncKeyboardTester
{
    public static class LogoManager
    {
        private static Image _logo;

        public static Image GetLogo()
        {
            if (_logo != null) return _logo;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                // Project ki embedded resources me logo dhoondo
                foreach (var name in asm.GetManifestResourceNames())
                {
                    if (name.EndsWith("logo.png", StringComparison.OrdinalIgnoreCase))
                    {
                        using (var stream = asm.GetManifestResourceStream(name))
                        {
                            using (var tempImg = Image.FromStream(stream))
                            {
                                // Naya transparent bitmap banayein
                                var bmp = new Bitmap(tempImg.Width, tempImg.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                                using (var g = Graphics.FromImage(bmp))
                                {
                                    g.Clear(Color.Transparent);
                                    g.DrawImage(tempImg, 0, 0);
                                }

                                // Pixel loop chala kar White background ko Transparent karein
                                for (int x = 0; x < bmp.Width; x++)
                                {
                                    for (int y = 0; y < bmp.Height; y++)
                                    {
                                        Color c = bmp.GetPixel(x, y);
                                        // Agar rang White ya White ke qareeb hai, toh gayab kardo
                                        if (c.R > 230 && c.G > 230 && c.B > 230)
                                        {
                                            bmp.SetPixel(x, y, Color.Transparent);
                                        }
                                    }
                                }
                                _logo = bmp;
                            }
                            return _logo;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public static void DrawLogo(Graphics g, RectangleF rect, Color? borderColor = null)
        {
            var img = GetLogo();
            if (img == null) return;

            var state = g.Save();

            // Image ko Circle (Ellipse) shape me clip karein
            var path = new GraphicsPath();
            path.AddEllipse(rect);
            g.SetClip(path);

            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, rect);
            g.Restore(state);

            // Border (Agar diya gaya hai)
            if (borderColor.HasValue)
            {
                using (var pen = new Pen(borderColor.Value, Math.Max(1f, rect.Width * 0.04f)))
                {
                    g.DrawEllipse(pen, rect);
                }
            }
        }
    }
}