using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JocoRobos.Cad
{
    /// <summary>
    /// CAD Hub's windows wait for the server with async/await, which comes back to SOLIDWORKS' window thread only if that thread has
    /// a Windows Forms synchronization context. SOLIDWORKS doesn't always leave one in place (1.13.7: the Submit window then tried
    /// to update itself from a background thread). Called on the window thread before awaiting.
    /// </summary>
    internal static class UiThread
    {
        internal static void Ensure()
        {
            if (!(System.Threading.SynchronizationContext.Current is WindowsFormsSynchronizationContext))
                System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        }
    }

    /// <summary>
    /// SOLIDWORKS' main window, as the owner of every CAD Hub window: owned windows stay in front of it, also after
    /// Alt+Tab. The handle comes from SOLIDWORKS itself; Windows' guess at the process's main window can be another window
    /// (or none), which left the Submit window unowned and hidden behind SOLIDWORKS.
    /// </summary>
    internal sealed class SolidWorksWindow : IWin32Window
    {
        internal static IntPtr Frame;
        public IntPtr Handle { get { return Frame != IntPtr.Zero ? Frame : Process.GetCurrentProcess().MainWindowHandle; } }
    }

    internal static class OperationDialog
    {
        internal static T Run<T>(string message, Func<T> action)
        {
            // Most operations finish in a moment: only show the window (which blocks SOLIDWORKS while files change) if one doesn't.
            var clock = Stopwatch.StartNew();
            var quick = Task.Run(action);
            try
            {
                if (quick.Wait(500)) return quick.Result;
            }
            catch (AggregateException error)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.GetBaseException()).Throw();
            }
            try { return Show(message, quick); }
            finally { ErrorLog.Slow("\"" + message + "\"", clock.ElapsedMilliseconds, 5000); }
        }

        private static T Show<T>(string message, Task<T> running)
        {
            T result = default(T);
            Exception failure = null;
            bool completed = false;
            using (var form = new Form { Text = "CAD Hub", ClientSize = new Size(480, 115),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, ControlBox = false, ShowInTaskbar = false })
            {
                form.Controls.Add(new Label { Text = message, AutoSize = false, Location = new Point(20, 18), Size = new Size(440, 38) });
                form.Controls.Add(new ProgressBar { Style = ProgressBarStyle.Marquee, Location = new Point(20, 70), Size = new Size(440, 18) });
                form.FormClosing += (s, e) => { if (!completed) e.Cancel = true; };
                form.Shown += async (s, e) =>
                {
                    UiThread.Ensure();
                    try { result = await running; }
                    catch (Exception exception) { failure = exception; }
                    finally { completed = true; form.Close(); }
                };
                form.ShowDialog(new SolidWorksWindow());
            }
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            return result;
        }
    }
}
