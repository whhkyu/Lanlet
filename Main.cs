using System;
using System.Windows.Forms;
using System.Threading;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
namespace JinChuan
{
    static class MainProgram
    {
        [STAThread]
        static int Main(string[] args)
        {
            ThreadPool.SetMinThreads(16, 16);
#if TEST
            if (args.Length != 1)
                return 1;
            var h = new Hub(args[0], Path.Combine(args[0], ".test-settings"));
            h.End = () => new System.Threading.Timer(
                _ => Environment.Exit(0), null, 200, Timeout.Infinite);
            try
            {
                h.Start();
                Console.WriteLine(h.Home);
                Console.Out.Flush();
                while (Console.ReadLine() != null)
                    break;
            }
            finally
            {
                h.Shutdown();
            }
#else
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool fresh;
            using (var evt = new EventWaitHandle(false, EventResetMode.AutoReset,
                                                 @"Local\Jinchuan.RC.Windows.v1.Show", out fresh))
            {
                if (!fresh)
                {
                    evt.Set();
                    return 0;
                }
                var menu = new ContextMenuStrip();
                var tray = new NotifyIcon();
                var ui = new Control();
                ui.CreateControl();
                var handle = ui.Handle;
                var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "近传收件箱",
                                        DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + "_" +
                                            Guid.NewGuid().ToString("N").Substring(0, 4));
                var hub = new Hub(root);
                Action close = () => Application.ExitThread();
                hub.End = () => ui.BeginInvoke(close);
                Action open = () =>
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(hub.Home) { UseShellExecute = true });
                    }
                    catch
                    {
                        MessageBox.Show("请在本机浏览器打开以下地址。请勿将此主机地址发送给他人。\r\n" +
                                            hub.Home,
                                        "近传");
                    }
                };
                try
                {
                    hub.Start();
                    menu.Items.Add("打开 Lanlet 近传", null, (s, e) => open());
                    menu.Items.Add("打开收件文件夹", null,
                                   (s, e) =>
                                   {
                                       try
                                       {
                                           hub.OpenFolder();
                                       }
                                       catch
                                       {
                                           MessageBox.Show(
                                               "无法打开收件箱，请确认近传有权写入所在文件夹。", "近传");
                                       }
                                   });
                    menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add(
                        "结束互传并退出", null,
                        (s, e) =>
                        {
                            if (MessageBox.Show("所有设备将断开连接。收件箱中的文件会保留。",
                                                "结束本次互传？", MessageBoxButtons.OKCancel,
                                                MessageBoxIcon.Question) == DialogResult.OK)
                                close();
                        });
                    tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    tray.Text = "Lanlet 近传 · 双击打开，右键查看菜单";
                    tray.ContextMenuStrip = menu;
                    tray.DoubleClick += (s, e) => open();
                    tray.Visible = true;
                    var poll = new System.Windows.Forms.Timer { Interval = 450 };
                    poll.Tick += (s, e) =>
                    {
                        if (evt.WaitOne(0))
                            open();
                    };
                    poll.Start();
                    open();
                    Application.Run();
                    poll.Dispose();
                }
                catch (Exception error)
                {
                    MessageBox.Show("启动失败。" + error.Message, "近传", MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                    return 1;
                }
                finally
                {
                    hub.Shutdown();
                    tray.Visible = false;
                    tray.Dispose();
                    menu.Dispose();
                    ui.Dispose();
                }
            }
#endif
            return 0;
        }
    }
}
