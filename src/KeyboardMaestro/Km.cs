namespace Loupedeck.KMMaestroPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Xml;

    // One macro from the Keyboard Maestro library.
    internal sealed class KmMacro
    {
        public String Uid { get; init; }
        public String Name { get; init; }
        public String Group { get; init; }
        public String GroupUid { get; init; }
        public Boolean Enabled { get; init; }
        public Boolean GroupEnabled { get; init; }
    }

    internal sealed class KmGroup
    {
        public String Uid { get; init; }
        public String Name { get; init; }
        public Boolean Enabled { get; init; }
        public List<KmMacro> Macros { get; } = new List<KmMacro>();
    }

    // How the last run of a macro went, for the button flash.
    internal enum RunState
    {
        Idle,
        Running,
        Succeeded,
        Failed,
    }

    // Everything that talks to Keyboard Maestro.
    //
    //  - The macro list comes from the library file that the editor saves
    //    (~/Library/Application Support/Keyboard Maestro/Keyboard Maestro Macros.plist), read with
    //    plutil so it works even while the editor is closed. It is re-read when the file changes.
    //  - Macros run through the Engine: do script "<UID>" with parameter "<value>". The parameter is
    //    what the macro sees as %TriggerValue%. The Engine only runs macros that are switched on,
    //    in groups that are switched on and active in the app in front.
    //  - Variables are read with the Engine's getvariable, polled once a second, only for variables
    //    that a button or dial on the device is showing, and only while the Engine is running
    //    (so the plugin never launches Keyboard Maestro by itself).
    //
    // The first time, macOS asks whether "Logi Plugin Service" may control Keyboard Maestro Engine.
    // Allow it (System Settings > Privacy & Security > Automation).
    internal sealed class Km
    {
        public const String EngineId = "com.stairways.keyboardmaestro.engine";
        private const String Separator = "\u001f";

        public static Km Instance { get; } = new Km();

        private static readonly String Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        public static readonly String LibraryFile = Path.Combine(Home, "Library", "Application Support", "Keyboard Maestro", "Keyboard Maestro Macros.plist");
        public static readonly String LogPath = Path.Combine(Home, "Library", "Logs", "KMMaestro.log");

        private readonly Object _gate = new Object();
        private List<KmGroup> _groups = new List<KmGroup>();
        private Dictionary<String, KmMacro> _byUid = new Dictionary<String, KmMacro>();
        private DateTime _libraryStamp = DateTime.MinValue;
        private String _libraryError;

        private readonly Dictionary<String, RunState> _runStates = new Dictionary<String, RunState>();
        private readonly Dictionary<String, String> _runErrors = new Dictionary<String, String>();

        private readonly Dictionary<String, String> _values = new Dictionary<String, String>();
        private readonly Dictionary<String, DateTime> _watched = new Dictionary<String, DateTime>();

        private Timer _timer;
        private Int32 _polling;

        // Raised (on a background thread) when the macro list changed.
        public event Action LibraryChanged;

        // Raised when a variable's value or a run state changed: redraw buttons.
        public event Action DisplayChanged;

        public String LibraryError => this._libraryError;

        public String LastError { get; private set; }

        public void Start()
        {
            this.ReloadIfChanged();
            this._timer = new Timer(_ => this.Tick(), null, 1000, 1000);
        }

        public void Stop()
        {
            this._timer?.Dispose();
            this._timer = null;
        }

        // ---- Library ---------------------------------------------------------------------------

        public IReadOnlyList<KmGroup> Groups
        {
            get
            {
                lock (this._gate)
                {
                    return this._groups;
                }
            }
        }

        public KmMacro Find(String uid)
        {
            if (String.IsNullOrEmpty(uid))
            {
                return null;
            }

            lock (this._gate)
            {
                return this._byUid.TryGetValue(uid, out var m) ? m : null;
            }
        }

        // Re-reads the library file if it was saved since the last read. Returns true if it changed.
        public Boolean ReloadIfChanged()
        {
            DateTime stamp;
            try
            {
                if (!File.Exists(LibraryFile))
                {
                    this._libraryError = "Keyboard Maestro library not found";
                    return false;
                }

                stamp = File.GetLastWriteTimeUtc(LibraryFile);
            }
            catch (Exception ex)
            {
                this._libraryError = ex.Message;
                return false;
            }

            if (stamp == this._libraryStamp)
            {
                return false;
            }

            var xml = Run("/usr/bin/plutil", new[] { "-convert", "xml1", "-o", "-", LibraryFile }, 30000, out var error);
            if (xml == null)
            {
                this._libraryError = "Couldn't read the Keyboard Maestro library";
                Log("plutil", error);
                return false;
            }

            List<KmGroup> groups;
            try
            {
                groups = ParseLibrary(xml);
            }
            catch (Exception ex)
            {
                this._libraryError = "Couldn't read the Keyboard Maestro library";
                Log("parsing the library", ex.ToString());
                return false;
            }

            lock (this._gate)
            {
                this._groups = groups;
                this._byUid = groups.SelectMany(g => g.Macros).GroupBy(m => m.Uid).ToDictionary(g => g.Key, g => g.First());
                this._libraryStamp = stamp;
                this._libraryError = null;
            }

            PluginLog.Info($"Keyboard Maestro library: {groups.Count} groups, {this._byUid.Count} macros");
            Raise(this.LibraryChanged);
            return true;
        }

        // The library is a plist: a dict whose MacroGroups array holds group dicts, each with Name,
        // UID and a Macros array of macro dicts (Name, UID). Switched-off ones have IsActive = false.
        // Smart groups have no Macros array and are skipped.
        private static List<KmGroup> ParseLibrary(String xml)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
            var doc = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(new StringReader(xml), settings))
            {
                doc.Load(reader);
            }

            var root = doc.SelectSingleNode("/plist/dict") as XmlElement;
            var groups = new List<KmGroup>();
            if (root == null || !(Value(root, "MacroGroups") is XmlElement groupArray))
            {
                return groups;
            }

            foreach (var g in groupArray.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "dict"))
            {
                if (!(Value(g, "Macros") is XmlElement macroArray))
                {
                    continue;
                }

                var group = new KmGroup
                {
                    Uid = Text(g, "UID") ?? "",
                    Name = Text(g, "Name") ?? "Untitled Macro Group",
                    Enabled = IsOn(g),
                };

                foreach (var m in macroArray.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "dict"))
                {
                    var uid = Text(m, "UID");
                    if (String.IsNullOrEmpty(uid))
                    {
                        continue;
                    }

                    group.Macros.Add(new KmMacro
                    {
                        Uid = uid,
                        Name = Text(m, "Name") ?? "Untitled Macro",
                        Group = group.Name,
                        GroupUid = group.Uid,
                        Enabled = IsOn(m),
                        GroupEnabled = group.Enabled,
                    });
                }

                group.Macros.Sort((a, b) => String.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                groups.Add(group);
            }

            groups.Sort((a, b) => String.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return groups;
        }

        // Keyboard Maestro marks switched-off groups and macros with IsActive = false, and leaves the
        // key out when they are on. Enabled is checked too, in case another version writes that.
        private static Boolean IsOn(XmlElement dict) => Flag(dict, "IsActive", true) && Flag(dict, "Enabled", true);

        // The element that follows <key>name</key> in a plist dict.
        private static XmlNode Value(XmlElement dict, String key)
        {
            var children = dict.ChildNodes.OfType<XmlElement>().ToList();
            for (var i = 0; i < children.Count - 1; i++)
            {
                if (children[i].Name == "key" && children[i].InnerText == key)
                {
                    return children[i + 1];
                }
            }

            return null;
        }

        private static String Text(XmlElement dict, String key) => Value(dict, key) is XmlElement e && e.Name == "string" ? e.InnerText : null;

        private static Boolean Flag(XmlElement dict, String key, Boolean fallback) => Value(dict, key) switch
        {
            XmlElement e when e.Name == "true" => true,
            XmlElement e when e.Name == "false" => false,
            _ => fallback,
        };

        // ---- Running macros --------------------------------------------------------------------

        // Run states are kept per macro and parameter, so two buttons that run the same macro with
        // different parameters flash on their own.
        private static String Key(String uid, String parameter) => uid + "\n" + (parameter ?? "");

        public RunState StateOf(String uid, String parameter = null)
        {
            lock (this._gate)
            {
                return uid != null && this._runStates.TryGetValue(Key(uid, parameter), out var s) ? s : RunState.Idle;
            }
        }

        public String ErrorOf(String uid, String parameter = null)
        {
            lock (this._gate)
            {
                return uid != null && this._runErrors.TryGetValue(Key(uid, parameter), out var e) ? e : null;
            }
        }

        // Runs a macro in the background and flashes its buttons: amber while running (only shown if
        // it takes a moment), green when done, red with a short message when it failed.
        // tag: which buttons flash. By default, those running this macro with this parameter; a
        // dial passes its own tag so its turns and presses all show on the dial.
        public void RunMacro(String uid, String parameter, String tag = null)
        {
            if (String.IsNullOrEmpty(uid))
            {
                return;
            }

            Task.Run(() => this.RunMacroAndWait(uid, parameter, flash: true, tag: tag));
        }

        // Runs a macro and waits until it finishes (up to a minute). Returns true if it ran.
        public Boolean RunMacroAndWait(String uid, String parameter, Boolean flash, String tag = null)
        {
            try
            {
                return this.RunMacroOnce(uid, parameter, flash, tag);
            }
            catch (Exception ex)
            {
                Log($"running macro {uid}", ex.ToString());
                return false;
            }
        }

        private Boolean RunMacroOnce(String uid, String parameter, Boolean flash, String tag)
        {
            var key = Key(uid, tag ?? parameter);
            // The Engine only runs macros that are switched on, in groups that are switched on and
            // active in the app in front. Catch the switched-off ones here, without asking KM.
            var known = this.Find(uid);
            if (known != null && (!known.Enabled || !known.GroupEnabled))
            {
                this.Fail(key, known.Enabled ? "Group is off" : "Macro is off");
                return false;
            }

            // Talking to the Engine would launch it, so check first.
            if (!EngineRunning())
            {
                this.Fail(key, "KM not running");
                return false;
            }

            if (flash)
            {
                this.SetState(key, RunState.Running, null);
            }

            var script = parameter == null
                ? "on run argv\nwith timeout of 60 seconds\ntell application id \"" + EngineId + "\" to do script (item 1 of argv)\nend timeout\nend run"
                : "on run argv\nwith timeout of 60 seconds\ntell application id \"" + EngineId + "\" to do script (item 1 of argv) with parameter (item 2 of argv)\nend timeout\nend run";
            var args = parameter == null ? new[] { "-e", script, uid } : new[] { "-e", script, uid, parameter };
            var clock = Stopwatch.StartNew();
            var result = Run("/usr/bin/osascript", args, 65000, out var error);
            var ok = result != null;
            if (clock.ElapsedMilliseconds > 2000)
            {
                Trace($"Slow run: macro {uid} ({this.Find(uid)?.Name ?? "unknown"}) with '{parameter}' took {clock.ElapsedMilliseconds} ms");
            }

            if (!ok)
            {
                this.LastError = Explain(error);
                Log($"running macro {uid} ({this.Find(uid)?.Name ?? "unknown"})", error);
            }

            // Dial turns don't flash, but a failure always shows, so a dead dial explains itself.
            if (flash || !ok)
            {
                this.SetState(key, ok ? RunState.Succeeded : RunState.Failed, ok ? null : Explain(error));
                var hold = ok ? 400 : 3000;
                Task.Delay(hold).ContinueWith(_ =>
                {
                    lock (this._gate)
                    {
                        if (this._runStates.TryGetValue(key, out var s) && (s == RunState.Succeeded || s == RunState.Failed))
                        {
                            this._runStates[key] = RunState.Idle;
                        }
                    }

                    Raise(this.DisplayChanged);
                });
            }

            // A macro that sets a variable on screen should update without waiting for the poll.
            this.PollSoon();
            return ok;
        }

        // Shows a failure on the macro's buttons for 3 seconds.
        private void Fail(String key, String message)
        {
            this.SetState(key, RunState.Failed, message);
            Task.Delay(3000).ContinueWith(_ =>
            {
                lock (this._gate)
                {
                    if (this._runStates.TryGetValue(key, out var s) && s == RunState.Failed)
                    {
                        this._runStates[key] = RunState.Idle;
                    }
                }

                Raise(this.DisplayChanged);
            });
        }

        private void SetState(String key, RunState state, String error)
        {
            lock (this._gate)
            {
                this._runStates[key] = state;
                if (error == null)
                {
                    this._runErrors.Remove(key);
                }
                else
                {
                    this._runErrors[key] = error;
                }
            }

            Raise(this.DisplayChanged);
        }

        // Short, button-sized explanations of osascript's errors.
        private static String Explain(String error)
        {
            error ??= "";
            if (error.Contains("-1743") || error.Contains("Not authorized") || error.Contains("not allowed"))
            {
                return "Allow in Automation";
            }

            if (error.Contains("-600") || error.Contains("isn’t running") || error.Contains("isn't running") || error.Contains("-10814") || error.Contains("Can’t get application"))
            {
                return "KM not running";
            }

            // "do script found no macros with a matching name (macros must be enabled, and in macro
            // groups that are enabled and currently active)": off, deleted, or its group isn't
            // active in the app in front.
            if (error.Contains("found no macros"))
            {
                return "Off or not active";
            }

            if (error.Contains("-1712") || error.Contains("timed out") || error.Contains("didn't answer"))
            {
                return "Timed out";
            }

            return "Macro failed";
        }

        // ---- Variables -------------------------------------------------------------------------

        // The value of a global variable, or null if it hasn't been read yet. Calling this also
        // marks the variable as on screen, so the poll keeps it up to date for the next 30 seconds
        // (visible buttons are redrawn every 4 seconds, which renews it).
        public String ValueOf(String variable)
        {
            if (String.IsNullOrWhiteSpace(variable))
            {
                return null;
            }

            variable = variable.Trim();
            lock (this._gate)
            {
                var isNew = !this._watched.ContainsKey(variable);
                this._watched[variable] = DateTime.UtcNow;
                if (isNew)
                {
                    this.PollSoon();
                }

                return this._values.TryGetValue(variable, out var v) ? v : null;
            }
        }

        public void SetVariable(String variable, String value)
        {
            if (String.IsNullOrWhiteSpace(variable) || !EngineRunning())
            {
                return;
            }

            var script = "on run argv\ntell application id \"" + EngineId + "\" to setvariable (item 1 of argv) to (item 2 of argv)\nend run";
            if (Run("/usr/bin/osascript", new[] { "-e", script, variable.Trim(), value ?? "" }, 5000, out var error) == null)
            {
                Log($"setting variable {variable}", error);
            }

            this.PollSoon();
        }

        private void PollSoon() => Task.Run(() => this.Poll());

        private Int32 _ticks;

        private void Tick()
        {
            try
            {
                this.ReloadIfChanged();

                // Every few seconds, ask the buttons to redraw. Drawing a button marks its variable
                // as on screen again, so variables keep being polled while they are visible even
                // when they don't change. (Without this, a variable that sat still for 10 seconds
                // stopped being polled, so its button never noticed the next change.)
                if (++this._ticks % 4 == 0)
                {
                    Boolean watching;
                    lock (this._gate)
                    {
                        watching = this._watched.Count > 0;
                    }

                    if (watching)
                    {
                        Raise(this.DisplayChanged);
                    }
                }

                this.Poll();
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, "Keyboard Maestro poll failed");
            }
        }

        private void Poll()
        {
            if (Interlocked.Exchange(ref this._polling, 1) == 1)
            {
                return;
            }

            try
            {
                String[] names;
                lock (this._gate)
                {
                    var cutoff = DateTime.UtcNow.AddSeconds(-30);
                    foreach (var stale in this._watched.Where(kv => kv.Value < cutoff).Select(kv => kv.Key).ToList())
                    {
                        this._watched.Remove(stale);
                    }

                    names = this._watched.Keys.ToArray();
                }

                if (names.Length == 0 || !EngineRunning())
                {
                    return;
                }

                var script = "on run argv\nset out to \"\"\ntell application id \"" + EngineId + "\"\nrepeat with n in argv\nset out to out & (getvariable (contents of n)) & (ASCII character 31)\nend repeat\nend tell\nreturn out\nend run";
                var args = new List<String> { "-e", script };
                args.AddRange(names);
                var result = Run("/usr/bin/osascript", args.ToArray(), 5000, out var error, trim: false);
                if (result == null)
                {
                    Log("reading variables", error);
                    return;
                }

                var parts = result.TrimEnd('\n').Split(Separator);
                var changed = false;
                lock (this._gate)
                {
                    for (var i = 0; i < names.Length && i < parts.Length; i++)
                    {
                        if (!this._values.TryGetValue(names[i], out var old) || old != parts[i])
                        {
                            this._values[names[i]] = parts[i];
                            changed = true;
                        }
                    }
                }

                if (changed)
                {
                    Raise(this.DisplayChanged);
                }
            }
            finally
            {
                Interlocked.Exchange(ref this._polling, 0);
            }
        }

        // Checked before every script sent to the Engine, so the plugin never launches Keyboard Maestro.
        private static Boolean EngineRunning()
        {
            try
            {
                return Process.GetProcessesByName("Keyboard Maestro Engine").Length > 0;
            }
            catch (Exception)
            {
                return true;
            }
        }

        // ---- Plumbing --------------------------------------------------------------------------

        // Calls every listener on its own, so one failing redraw can't break a run or a poll.
        private static void Raise(Action listeners)
        {
            if (listeners == null)
            {
                return;
            }

            foreach (Action listener in listeners.GetInvocationList())
            {
                try
                {
                    listener();
                }
                catch (Exception ex)
                {
                    PluginLog.Warning(ex, "Redrawing a button failed");
                }
            }
        }

        // Runs a program with arguments passed as-is (no shell, so names and parameters need no
        // quoting). Returns its output, or null if it failed or timed out.
        private static String Run(String program, String[] args, Int32 timeoutMs, out String error, Boolean trim = true)
        {
            error = null;
            var start = new ProcessStartInfo(program)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var a in args)
            {
                start.ArgumentList.Add(a);
            }

            try
            {
                using (var process = Process.Start(start))
                {
                    var output = process.StandardOutput.ReadToEndAsync();
                    var stderr = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(timeoutMs))
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch (Exception)
                        {
                        }

                        error = "Keyboard Maestro didn't answer (timed out)";
                        return null;
                    }

                    if (process.ExitCode != 0)
                    {
                        error = stderr.Result.Trim();
                        return null;
                    }

                    return trim ? output.Result.Trim() : output.Result;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        // Failures go to ~/Library/Logs/KMMaestro.log (newest at the end): send it with a bug report.
        private static readonly Object LogGate = new Object();

        // A diagnostic line in ~/Library/Logs/KMMaestro.log.
        public static void Trace(String what) => Log(what, "(trace)");

        private static void Log(String what, String error)
        {
            PluginLog.Warning($"{what}: {error}");
            try
            {
                lock (LogGate)
                {
                    var info = new FileInfo(LogPath);
                    if (info.Exists && info.Length > 1_000_000)
                    {
                        info.Delete();
                    }

                    Directory.CreateDirectory(info.DirectoryName);
                    File.AppendAllText(LogPath, $"==== {DateTime.Now:yyyy-MM-dd HH:mm:ss} {what}\n{error}\n\n");
                }
            }
            catch (Exception)
            {
                // Logging must never break a command.
            }
        }
    }
}
