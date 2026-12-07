using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SolidWorks.Interop.swpublished;

[assembly: ComVisible(false)]

namespace JocoRobos.Cad
{
    // DispIds stay as they were in 1.x: SOLIDWORKS calls callbacks by name, but keeping them avoids surprises with cached layouts.
    [ComVisible(true)]
    [Guid("01CE207C-1D59-4DCB-BE56-1FF3815061F1")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IAddinCallbacks
    {
        [DispId(3)] int CanRun();
        [DispId(11)] void InstallUpdate();
        [DispId(20)] void ShowLibrary();
        [DispId(22)] void CopyDiagnostics();
        [DispId(27)] void MakeGear();
        [DispId(28)] void BeltChainCalculator();
        [DispId(29)] void LightenPlate();
        [DispId(33)] void MakeSprocket();
        [DispId(34)] void MakePulley();
        [DispId(35)] void MakeShaft();
        [DispId(37)] void GearRatio();
        [DispId(43)] void MountingPattern();
    }

    /// <summary>
    /// CAD Hub for SOLIDWORKS: FRCDesignLib parts in a side panel (LocalFrc), the modeling tools on the CAD Hub tab (AddinTools),
    /// and automatic updates from the team server (UpdateFeed). Everything works on this computer alone; nothing signs in.
    /// </summary>
    [ComVisible(true)]
    [Guid(Addin.ClassId)]
    [ProgId("JocoRobos.Cad.Addin")]
    [ClassInterface(ClassInterfaceType.None)]
    [ComDefaultInterface(typeof(IAddinCallbacks))]
    public sealed partial class Addin : ISwAddin, IAddinCallbacks
    {
        public const string ClassId = "E219FE9C-5919-4BE5-98B7-A518C11AD901";
        private const string Title = "CAD Hub";
        // Before 1.4 the add-in was called JOCO ROBOS CAD: its old CommandManager tab is removed on the first start.
        private const string OldTitle = "JOCO ROBOS CAD";
        private const int GroupId = 591915;
        private static readonly int[] OldGroupIds = { 591901, 591902, 591903, 591904, 591905, 591906, 591907, 591908, 591909, 591910, 591911, 591912, 591913, 591914 };
        // Bump when toolbar commands change so SOLIDWORKS rebuilds its cached layout. 591935: 2.0, team robot commands removed.
        private const int LayoutVersion = 591935;
        private const string SettingsKey = @"Software\JOCO ROBOS\CAD";
        private SldWorks application;
        private CommandManager commands;
        private bool busy;
        private TaskpaneView taskpane;
        private CadHubPane pane;
        // A short confirmation at the top of the panel instead of another OK dialog.
        private string flash;
        private Timer flashTimer, updateTimer;
        private AddinRelease offeredUpdate;
        private string promptedVersion;
        private bool checkingUpdates;

        public bool ConnectToSW(object ThisSW, int Cookie)
        {
            try
            {
                application = (SldWorks)ThisSW;
                Instance = this;
                // Can't stop SOLIDWORKS from closing on an escaped error, but leaves a record of why.
                AppDomain.CurrentDomain.UnhandledException += (s, e) => ErrorLog.Write("unhandled", e.ExceptionObject as Exception ?? new Exception(Convert.ToString(e.ExceptionObject)));
                if (!application.SetAddinCallbackInfo2(0, this, Cookie))
                    throw new InvalidOperationException("SOLIDWORKS could not register the callbacks.");
                try { SolidWorksWindow.Frame = new IntPtr(((Frame)application.Frame()).GetHWndx64()); }
                catch (Exception exception) { ErrorLog.Write("main window handle", exception); }
                commands = application.GetCommandManager(Cookie);
                CreateCommands();
                // The panel is a convenience; the toolbar must still work if it cannot be created.
                try { CreatePane(); }
                catch (Exception exception) { ErrorLog.Write("panel", exception); }
                StartUpdateChecks();
                return true;
            }
            catch (Exception exception)
            {
                Message("The add-in could not load.\n\n" + exception.Message, MessageBoxIcon.Error);
                DisconnectFromSW();
                return false;
            }
        }

        private void CreateCommands()
        {
            using (RegistryKey settings = Registry.CurrentUser.CreateSubKey(SettingsKey))
            {
                bool migrate = Convert.ToInt32(settings.GetValue("CommandLayout", 0)) != LayoutVersion;
                if (migrate)
                    foreach (int old in OldGroupIds)
                        try { commands.RemoveCommandGroup2(old, false); }
                        catch (Exception exception) { ErrorLog.Write("remove old toolbar " + old, exception); }
                int error = 0;
                CommandGroup group = commands.CreateCommandGroup2(GroupId, Title, "FRCDesignLib parts and FRC modeling tools", Title, -1, migrate, ref error);
                if (group == null) throw new InvalidOperationException("Could not create toolbar. API code: " + error);
                // One strip per size; each command's image index picks its icon (see tools/make-icons.py).
                string[] strips = IconFiles("toolbar"), mains = IconFiles("main");
                if (strips != null) group.IconList = strips;
                if (mains != null) group.MainIconList = mains;
                int both = (int)swCommandItemType_e.swMenuItem | (int)swCommandItemType_e.swToolbarItem;
                int menu = (int)swCommandItemType_e.swMenuItem;
                int library = Add(group, "FRCDesignLib", "Find a motor, bearing, gear, tube… from FRCDesignLib and insert it", nameof(ShowLibrary), 19, both, 4);
                group.AddSpacer2(-1, menu);
                int gear = Add(group, "Spur Gear", "A spur gear from tooth count, pitch, pressure angle, width and bore (an editable CAD Hub feature in a part)", nameof(MakeGear), 26, both, 18);
                int beltChain = Add(group, "Belt and Chain", "Center distance for HTD/GT2 belts and #25/#35 chain, and the lengths for a distance you want", nameof(BeltChainCalculator), 27, both, 23);
                int sprocket = Add(group, "Sprocket", "A #25 or #35 roller chain sprocket: teeth, bore, hub (an editable CAD Hub feature)", nameof(MakeSprocket), 32, both, 25);
                int pulley = Add(group, "Timing Pulley", "An HTD 5 mm or GT2 3 mm pulley: teeth, belt width, flanges, bore, hub (an editable CAD Hub feature)", nameof(MakePulley), 33, both, 26);
                int shaft = Add(group, "Shaft", "A hex or round shaft, plain or with turned ends (an editable CAD Hub feature)", nameof(MakeShaft), 34, both, 27);
                int ratio = Add(group, "Gear Ratio", "Motor, up to three stages and a wheel: the ratio, output speed and robot speed", nameof(GearRatio), 36, both, 29);
                int mounting = Add(group, "Mounting Pattern", "Motor face (NEO, Kraken, Falcon, CIM), VersaPlanetary or REV/ThriftyBot 1/2in grid holes, centered where you click", nameof(MountingPattern), 42, both, 35);
                int lighten = Add(group, "Lighten Plate", "Pockets with ribs between the holes of a flat plate (select its face first), with the weight saved", nameof(LightenPlate), 28, both, 21);
                group.AddSpacer2(-1, menu);
                Add(group, "Install Add-in Update", "Check for a newer CAD Hub and install it", nameof(InstallUpdate), 10, menu, 17);
                Add(group, "Copy Diagnostics", "Copy a report (no keys or passwords) to send to whoever helps you when something's wrong", nameof(CopyDiagnostics), 21, menu);
                group.HasMenu = true;
                group.HasToolbar = true;
                if (!group.Activate()) throw new InvalidOperationException("Could not activate toolbar.");
                foreach (int type in new[] { (int)swDocumentTypes_e.swDocPART, (int)swDocumentTypes_e.swDocASSEMBLY, (int)swDocumentTypes_e.swDocDRAWING })
                {
                    if (migrate)
                        try { var renamed = commands.GetCommandTab(type, OldTitle); if (renamed != null) commands.RemoveCommandTab(renamed); }
                        catch (Exception exception) { ErrorLog.Write("remove old tab", exception); }
                    CommandTab existing = commands.GetCommandTab(type, Title);
                    if (migrate && existing != null) { commands.RemoveCommandTab(existing); existing = null; }
                    if (existing != null) continue;
                    CommandTab tab = commands.AddCommandTab(type, Title);
                    if (tab == null) throw new InvalidOperationException("Could not create CommandManager tab.");
                    int below = (int)swCommandTabButtonTextDisplay_e.swCommandTabButton_TextBelow;
                    foreach (var section in new[] { new[] { library }, new[] { lighten, mounting }, new[] { gear, sprocket, pulley, shaft }, new[] { beltChain, ratio } })
                    {
                        CommandTabBox box = tab.AddCommandTabBox();
                        int[] ids = section.Select(x => group.get_CommandID(x)).ToArray();
                        if (box == null || !box.AddCommands(ids, ids.Select(x => below).ToArray()))
                        {
                            commands.RemoveCommandTab(tab);
                            throw new InvalidOperationException("Could not add CommandManager buttons.");
                        }
                    }
                }
                settings.SetValue("CommandLayout", LayoutVersion, RegistryValueKind.DWord);
            }
        }

        private int Add(CommandGroup group, string name, string hint, string callback, int id, int options, int image = -1)
        {
            int index = group.AddCommandItem2(name, -1, hint, name, image, callback, nameof(CanRun), id, options);
            if (index < 0) throw new InvalidOperationException("Could not add " + name + ".");
            return index;
        }

        internal static string IconFolder
        {
            get { return Path.Combine(Path.GetDirectoryName(typeof(Addin).Assembly.Location), "Icons"); }
        }

        // SOLIDWORKS picks the size it needs from 20, 32, 40, 64, 96, and 128 px files; null if they're missing.
        private static string[] IconFiles(string prefix)
        {
            var files = new[] { 20, 32, 40, 64, 96, 128 }.Select(size => Path.Combine(IconFolder, prefix + "_" + size + ".png")).ToArray();
            return files.All(File.Exists) ? files : null;
        }

        public int CanRun() { return application != null && !busy ? 1 : 0; }

        private void Execute(Action action, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
        {
            if (CanRun() == 0) return;
            busy = true;
            try { action(); }
            catch (Exception exception)
            {
                ErrorLog.Write("command " + name, exception);
                Message(exception.Message, MessageBoxIcon.Error);
            }
            finally { busy = false; }
        }

        // ---------- the panel ----------

        private void CreatePane()
        {
            string[] mains = IconFiles("main");
            if (mains != null) taskpane = application.CreateTaskpaneView3(mains, Title);
            if (taskpane == null)
            {
                // The plain "C" is only a fallback if the icon files are missing.
                string icon = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "JocoRobos.Cad", "pane.bmp");
                Directory.CreateDirectory(Path.GetDirectoryName(icon));
                using (var bitmap = new System.Drawing.Bitmap(16, 18))
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                using (var font = new System.Drawing.Font("Segoe UI", 8f, System.Drawing.FontStyle.Bold))
                {
                    graphics.Clear(System.Drawing.Color.FromArgb(31, 95, 191));
                    graphics.DrawString("C", font, System.Drawing.Brushes.White, 2, 1);
                    bitmap.Save(icon, System.Drawing.Imaging.ImageFormat.Bmp);
                }
                taskpane = application.CreateTaskpaneView2(icon, Title);
            }
            if (taskpane == null) throw new InvalidOperationException("SOLIDWORKS did not create the task pane.");
            pane = new CadHubPane(InsertFromFrcDesign, InstallUpdate, CopyDiagnostics);
            pane.CreateControl();
            if (!taskpane.DisplayWindowFromHandlex64(pane.Handle.ToInt64()))
                throw new InvalidOperationException("SOLIDWORKS did not accept the task pane window.");
            flashTimer = new Timer { Interval = 15000 };
            flashTimer.Tick += (s, e) => { flashTimer.Stop(); flash = null; RenderPane(); };
        }

        // Runs on SOLIDWORKS' UI thread, later. An error escaping there would close SOLIDWORKS, so it's logged instead.
        private void OnUi(string where, Action action)
        {
            try
            {
                if (pane == null || pane.IsDisposed) return;
                pane.BeginInvoke((Action)(() =>
                {
                    try { action(); }
                    catch (Exception exception) { ErrorLog.Write(where, exception); }
                }));
            }
            catch (Exception exception) { ErrorLog.Write(where, exception); }
        }

        private void RenderPane()
        {
            if (pane == null || pane.IsDisposed) return;
            try { pane.Show(offeredUpdate == null ? null : "CAD Hub " + offeredUpdate.Version + " is available.", flash); }
            catch (Exception exception) { ErrorLog.Write("panel", exception); }
        }

        private void ShowFlash(string text)
        {
            flash = text;
            if (flashTimer != null) { flashTimer.Stop(); flashTimer.Start(); }
            RenderPane();
        }

        public void ShowLibrary()
        {
            try
            {
                if (taskpane == null || pane == null) { Message("The CAD Hub panel couldn't be created. Copy Diagnostics (Tools → CAD Hub) and send them to whoever helps you."); return; }
                taskpane.ShowView();
                pane.FocusSearch();
            }
            catch (Exception exception) { ErrorLog.Write("show library", exception); }
        }

        // ---------- FRCDesignLib ----------

        // The part from Onshape the first time this computer uses it (saved under Documents\CAD Hub\FRCDesignLib), then inserted into
        // the open assembly, or opened on its own when no assembly that can be changed is open.
        private void InsertFromFrcDesign(FrcItem item, Dictionary<string, string> configuration, int copies)
        {
            Execute(() =>
            {
                var plan = OperationDialog.Run("Checking " + item.Name + "…", () => LocalFrc.Shared.Plan(item.Id, configuration));
                if (!File.Exists(plan.Path))
                {
                    string staging = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                        "JocoRobos.Cad", "imports", plan.Fingerprint, "export.x_t");
                    OperationDialog.Run("Getting " + plan.Name + " from FRCDesignLib (first time only)…", () => { LocalFrc.Shared.Export(plan, staging); return true; });
                    SaveNeutralAsPart(staging, plan.Path, plan.Name);
                }
                LocalFrc.Remember(plan);
                var doc = application.ActiveDoc as ModelDoc2;
                var assembly = doc != null && doc.GetType() == (int)swDocumentTypes_e.swDocASSEMBLY && !doc.IsOpenedReadOnly() ? doc : null;
                if (assembly != null)
                {
                    for (int i = 0; i < Math.Max(1, copies); i++) AddToAssembly(assembly, plan.Path, "", i * 0.05);
                    ShowFlash("✓ Inserted " + (copies > 1 ? copies + "× " : "") + plan.Name + ". Mate it and save.");
                    return;
                }
                int errors = 0, warnings = 0;
                if (application.OpenDoc6(plan.Path, (int)swDocumentTypes_e.swDocPART, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref errors, ref warnings) == null)
                    throw new InvalidOperationException(plan.Name + " is saved at\n" + plan.Path + "\nbut SOLIDWORKS couldn't open it (error " + errors + "). Open it from there.");
                ShowFlash("✓ " + plan.Name + " is open (saved in Documents\\CAD Hub\\FRCDesignLib). Open an assembly first to insert it straight in.");
            });
        }

        // Opens a downloaded Parasolid and saves it as a SOLIDWORKS part at target, then deletes the download's folder.
        private void SaveNeutralAsPart(string staging, string target, string name)
        {
            int errors = 0;
            // Without 3D Interconnect: a linked import keeps pointing at export.x_t, which is deleted below. A plain import is self-contained.
            int interconnect = (int)swUserPreferenceToggle_e.swMultiCAD_Enable3DInterconnect;
            bool wasLinking = application.GetUserPreferenceToggle(interconnect);
            ModelDoc2 imported;
            application.SetUserPreferenceToggle(interconnect, false);
            try { imported = application.LoadFile4(staging, "r", null, ref errors) as ModelDoc2; }
            finally { application.SetUserPreferenceToggle(interconnect, wasLinking); }
            if (imported == null)
                throw new InvalidOperationException("SOLIDWORKS could not open the downloaded " + name + " (error " + errors + "). Nothing was inserted.");
            try
            {
                if (imported.GetType() != (int)swDocumentTypes_e.swDocPART)
                    throw new InvalidOperationException(name + " came in as an assembly, which isn't supported yet. Nothing was inserted.");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                int saveErrors = 0, warnings = 0;
                bool saved = imported.Extension.SaveAs3(target, (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                    (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref saveErrors, ref warnings) && File.Exists(target);
                if (!saved) throw new InvalidOperationException("Could not save " + name + " as a SOLIDWORKS part (error " + saveErrors + "). Nothing was inserted.");
            }
            finally { application.CloseDoc(imported.GetTitle()); }
            try { Directory.Delete(Path.GetDirectoryName(staging), true); }
            catch (Exception exception) { ErrorLog.Write("import cleanup", exception); }
        }

        private void AddToAssembly(ModelDoc2 assemblyDoc, string path, string configuration = "", double offset = 0)
        {
            bool wasOpen = OpenDocuments().Any(d => String.Equals(d.GetPathName(), path, StringComparison.OrdinalIgnoreCase));
            int errors = 0, warnings = 0;
            int type = path.EndsWith(".sldasm", StringComparison.OrdinalIgnoreCase) ? (int)swDocumentTypes_e.swDocASSEMBLY : (int)swDocumentTypes_e.swDocPART;
            // SOLIDWORKS requires the component to be loaded before AddComponent5. Loaded without a window: opening and closing
            // one would leave SOLIDWORKS showing whatever window was behind it instead of this assembly.
            if (!wasOpen) application.DocumentVisible(false, type);
            ModelDoc2 component;
            try { component = application.OpenDoc6(path, type, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref errors, ref warnings); }
            finally { if (!wasOpen) application.DocumentVisible(true, type); }
            if (component == null) throw new InvalidOperationException("SOLIDWORKS could not open " + Path.GetFileName(path) + " (error " + errors + "). Insert it yourself from:\n" + path);
            int activateErrors = 0;
            application.ActivateDoc3(assemblyDoc.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref activateErrors);
            var added = ((AssemblyDoc)assemblyDoc).AddComponent5(path, (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig,
                "", false, configuration ?? "", offset, 0, 0);
            if (!wasOpen) application.CloseDoc(component.GetTitle());
            // Whatever happened above, end on the assembly the part went into.
            application.ActivateDoc3(assemblyDoc.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref activateErrors);
            if (added == null) throw new InvalidOperationException("SOLIDWORKS could not insert " + Path.GetFileName(path) + ". Drag it in from:\n" + path);
        }

        private IEnumerable<ModelDoc2> OpenDocuments()
        {
            for (var doc = application.GetFirstDocument() as ModelDoc2; doc != null; doc = doc.GetNext() as ModelDoc2)
                yield return doc;
        }

        // ---------- add-in updates ----------

        // Quietly at startup and then hourly: a newer CAD Hub is offered once per version per session, and stays in the panel.
        private void StartUpdateChecks()
        {
            try
            {
                string failed = Updater.TakeFailedUpdate();
                if (failed != null) Message(failed, MessageBoxIcon.Warning);
            }
            catch (Exception exception) { ErrorLog.Write("failed update check", exception); }
            if (!UpdateFeed.Available || pane == null) return;
            updateTimer = new Timer { Interval = 60 * 60 * 1000 };
            updateTimer.Tick += (s, e) => CheckForUpdate();
            updateTimer.Start();
            CheckForUpdate();
        }

        private void CheckForUpdate()
        {
            if (checkingUpdates) return;
            checkingUpdates = true;
            Task.Run(() => UpdateFeed.Latest()).ContinueWith(task => OnUi("update check", () =>
            {
                checkingUpdates = false;
                if (task.Status != TaskStatus.RanToCompletion)
                {
                    // The server being down mustn't bother anyone: tried again in an hour.
                    ErrorLog.Write("update check", task.Exception?.GetBaseException() ?? new Exception("cancelled"));
                    return;
                }
                offeredUpdate = Updater.Offer(task.Result, Updater.Current);
                RenderPane();
                if (offeredUpdate != null && promptedVersion != offeredUpdate.Version && !busy)
                {
                    promptedVersion = offeredUpdate.Version;
                    InstallUpdate();
                }
            }));
        }

        public void InstallUpdate()
        {
            Execute(() =>
            {
                if (!UpdateFeed.Available)
                    throw new InvalidOperationException("This copy of CAD Hub doesn't check for updates. Ask for the newest installer and run it.");
                var offer = Updater.Offer(OperationDialog.Run("Checking for a newer CAD Hub…", UpdateFeed.Latest), Updater.Current);
                offeredUpdate = offer;
                RenderPane();
                if (offer == null) { Message("CAD Hub " + Updater.Current + " is the newest version."); return; }
                string question = "CAD Hub " + offer.Version + " is available (you have " + Updater.Current + ")." +
                    "\n\nInstall it now? It downloads first; Windows then asks for permission. " +
                    "When you close SOLIDWORKS it installs and SOLIDWORKS reopens. Your files are not touched.";
                if (MessageBox.Show(new SolidWorksWindow(), question, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                string installer = OperationDialog.Run("Downloading CAD Hub " + offer.Version + "…", () => Updater.Download(UpdateFeed.Login, offer, UpdateFeed.Folder));
                try { Updater.Launch(installer); }
                catch (System.ComponentModel.Win32Exception exception) when (exception.NativeErrorCode == 1223)
                {
                    Message("Update cancelled. It stays available in the CAD Hub panel.", MessageBoxIcon.Warning);
                    return;
                }
                Message("Update " + offer.Version + " is ready.\n\nSave your work and close SOLIDWORKS. The update installs by itself and SOLIDWORKS reopens.");
            });
        }

        // ---------- diagnostics ----------

        // What someone helping needs, copied and saved as a file. No keys or passwords: Diagnostics.Sanitize scrubs anything that looks like one.
        public void CopyDiagnostics()
        {
            Execute(() =>
            {
                var text = new System.Text.StringBuilder();
                Action<string, object> line = (label, value) => text.Append(label).Append(": ").Append(value).Append("\r\n");
                text.Append("CAD Hub diagnostics — ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")).Append("\r\n\r\n");
                line("Add-in", Updater.Current + (Updater.IsDevelopmentBuild ? " (dev build)" : ""));
                string revision;
                try { revision = application.RevisionNumber(); } catch (Exception exception) { revision = "unknown (" + exception.Message + ")"; }
                line("SOLIDWORKS", revision);
                line("Windows", System.Environment.OSVersion.VersionString + (System.Environment.Is64BitOperatingSystem ? " 64-bit" : ""));
                line(".NET", System.Environment.Version);
                line("Onshape key built in", BuildSecrets.HasOnshapeKey ? "yes" : "no");
                line("Automatic updates", UpdateFeed.Available ? "yes, from " + UpdateFeed.Server.Host : "no (this build has no update code)");
                line("Update offered", offeredUpdate?.Version ?? "(none)");
                line("Parts folder", Path.Combine(LocalFrc.Root, "FRCDesignLib"));
                try
                {
                    var docs = OpenDocuments().Where(d => d.Visible).Select(d => Path.GetFileName(d.GetPathName()) + (d.IsOpenedReadOnly() ? " (read-only)" : "") + (d.GetSaveFlag() ? " (unsaved)" : "")).ToList();
                    text.Append("\r\nOpen windows (").Append(docs.Count).Append("): ").Append(String.Join(", ", docs.Take(15))).Append("\r\n");
                }
                catch (Exception exception) { line("Open windows", "unreadable: " + exception.Message); }
                text.Append("\r\n--- ").Append(Path.GetFileName(ErrorLog.FilePath)).Append(" (latest) ---\r\n");
                try
                {
                    var lines = File.Exists(ErrorLog.FilePath) ? File.ReadAllLines(ErrorLog.FilePath) : new string[0];
                    text.Append(lines.Length == 0 ? "(empty)" : String.Join("\r\n", lines.Skip(Math.Max(0, lines.Length - 80)))).Append("\r\n");
                }
                catch (Exception exception) { text.Append("unreadable: ").Append(exception.Message).Append("\r\n"); }
                string report = Diagnostics.Sanitize(text.ToString());
                string folder = Path.Combine(Path.GetDirectoryName(ErrorLog.FilePath), "diagnostics");
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, "CAD-Hub-diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
                File.WriteAllText(file, report);
                try { Clipboard.SetText(report); } catch (Exception exception) { ErrorLog.Write("diagnostics clipboard", exception); }
                ShowFlash("✓ Diagnostics copied. Paste them to whoever helps you (also saved as a file).");
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + file + "\"");
            });
        }

        // ---------- shutting down ----------

        public bool DisconnectFromSW()
        {
            if (busy) return false;
            try
            {
                updateTimer?.Stop();
                updateTimer?.Dispose();
                flashTimer?.Dispose();
                taskpane?.DeleteView();
                pane?.Dispose();
            }
            catch (Exception exception) { System.Diagnostics.Trace.WriteLine(exception); }
            try { if (commands != null) commands.RemoveCommandGroup2(GroupId, true); }
            catch (Exception exception) { System.Diagnostics.Trace.WriteLine(exception); }
            // Unreleased COM references can keep SLDWORKS.exe running after its window closes,
            // which also stops a waiting update from installing.
            Release(taskpane);
            Release(commands);
            Release(application);
            updateTimer = flashTimer = null;
            taskpane = null;
            pane = null;
            commands = null;
            application = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            return true;
        }

        private static void Release(object comObject)
        {
            try { if (comObject != null && Marshal.IsComObject(comObject)) Marshal.FinalReleaseComObject(comObject); }
            catch (Exception exception) { System.Diagnostics.Trace.WriteLine(exception); }
        }

        private static void Message(string text, MessageBoxIcon icon = MessageBoxIcon.Information)
        {
            MessageBox.Show(new SolidWorksWindow(), text, Title, MessageBoxButtons.OK, icon);
        }
    }
}
