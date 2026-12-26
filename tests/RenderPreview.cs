using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using SilverPalaceCleanup;

internal static class RenderPreview
{
    [STAThread]
    private static int Main(string[] args)
    {
        string fixture = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            @"fixture\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe"));
        string sleeper = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SleepFixture.exe"));
        if (!File.Exists(sleeper))
        {
            Console.WriteLine("SleepFixture.exe not found");
            return 2;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(fixture));
        File.Copy(sleeper, fixture, true);
        Process dummy = Process.Start(fixture);
        try
        {
            Thread.Sleep(300);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (MainForm form = new MainForm())
            {
                // Keep the preview completely off-screen so the test cannot
                // interrupt whatever is on the user's desktop.
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-20000, -20000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                Thread.Sleep(150);
                Application.DoEvents();
                Bitmap bitmap = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
                bitmap.Save(args[0], System.Drawing.Imaging.ImageFormat.Png);
                bitmap.Dispose();
                form.Close();
            }

            if (args.Length > 1)
            {
                using (ShaderCacheForm cacheForm = new ShaderCacheForm())
                {
                    cacheForm.StartPosition = FormStartPosition.Manual;
                    cacheForm.Location = new Point(-20000, -20000);
                    cacheForm.ShowInTaskbar = false;
                    cacheForm.Show();
                    Application.DoEvents();
                    Thread.Sleep(150);
                    Application.DoEvents();
                    Bitmap cacheBitmap = new Bitmap(cacheForm.Width, cacheForm.Height);
                    cacheForm.DrawToBitmap(cacheBitmap, new Rectangle(0, 0, cacheForm.Width, cacheForm.Height));
                    cacheBitmap.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    cacheBitmap.Dispose();
                    cacheForm.Close();
                }
            }
        }
        finally
        {
            try
            {
                if (!dummy.HasExited)
                {
                    dummy.Kill();
                    dummy.WaitForExit(2000);
                }
            }
            catch
            {
            }
            try { File.Delete(fixture); } catch { }
        }

        Console.WriteLine("Rendered " + args[0]);
        return 0;
    }
}
