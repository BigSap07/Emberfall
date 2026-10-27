using System;
using System.IO;
using UnityEngine;
using Emberfall.Core.Session;

namespace Emberfall.Game
{
    /// <summary>
    /// THE DEVICE LOG, WIRED (R78, DeviceLogSwitch). Every line the game prints goes through DeviceLogRules.Lines (which
    /// withholds a secret or a piece of save data before it is kept) into a DeviceLogBuffer of the last
    /// DeviceLogRules.MaxLines lines, and the buffer is written to Application.persistentDataPath/emberfall_device_log.txt
    /// with the build id on top. An exception or an unhandled exception is written at once; anything else at most every
    /// FlushSeconds, and on pause and quit. The previous session's lines are carried over on start, so the lines before a
    /// crash survive the next launch.
    ///
    /// IT ONLY WATCHES. It changes no profile, no screen and no fight, it never reads the save, and nothing leaves the
    /// device by itself: the Settings page shows the path and copies it. It never throws into the game: a failed write
    /// is dropped and tried again at the next flush.
    /// </summary>
    public sealed class DeviceLogService
    {
        /// <summary>The longest unflushed lines wait before they are written.</summary>
        public const float FlushSeconds = 2f;

        public static DeviceLogService Instance { get; private set; }

        private readonly object _gate = new object();
        private readonly object _writeGate = new object();
        private readonly DeviceLogBuffer _buffer = new DeviceLogBuffer(DeviceLogRules.MaxLines);
        private readonly string _path;
        private readonly string _header;
        private bool _dirty;
        private float _sinceFlush;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (Instance != null) Instance.Unhook();
            Instance = null;
        }

        /// <summary>Where the file is, whether or not the log runs; the Settings page shows it.</summary>
        public static string FilePath
        {
            get { return Path.Combine(Application.persistentDataPath, DeviceLogRules.FileName); }
        }

        /// <summary>Starts the log once. Never throws; returns null with the switch off or on any failure.</summary>
        public static DeviceLogService Install()
        {
            if (!DeviceLogSwitch.Enabled) return null;
            if (Instance != null) return Instance;
            try { Instance = new DeviceLogService(); }
            catch (Exception) { Instance = null; }
            return Instance;
        }

        private DeviceLogService()
        {
            _path = FilePath;
            _header = DeviceLogRules.Header(BuildStamp.Label, Application.platform.ToString(),
                                            DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
            try
            {
                if (File.Exists(_path)) _buffer.AddRange(DeviceLogRules.Carried(File.ReadAllLines(_path)));
            }
            catch (Exception) { }
            _buffer.Add("---- " + _header);
            Application.logMessageReceivedThreaded += OnLog;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandled;
            Flush();
        }

        private void Unhook()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandled;
        }

        private static string Clock()
        {
            return DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        }

        private void OnLog(string message, string stack, LogType type)
        {
            string kind = type.ToString();
            lock (_gate)
            {
                _buffer.AddRange(DeviceLogRules.Lines(Clock(), kind, message, stack));
                _dirty = true;
            }
            if (type == LogType.Exception) Flush();
        }

        private void OnUnhandled(object sender, UnhandledExceptionEventArgs args)
        {
            Exception error = args != null ? args.ExceptionObject as Exception : null;
            string message = error != null ? error.GetType().Name + ": " + error.Message : "unhandled exception";
            lock (_gate)
            {
                _buffer.AddRange(DeviceLogRules.Lines(Clock(), "Unhandled", message, error != null ? error.StackTrace : ""));
                _dirty = true;
            }
            Flush();
        }

        /// <summary>Called by GameApp every frame: writes the file when lines have waited FlushSeconds.</summary>
        public static void Tick(float unscaledDelta)
        {
            DeviceLogService log = Instance;
            if (log == null) return;
            log._sinceFlush += unscaledDelta;
            if (log._sinceFlush < FlushSeconds || !log._dirty) return;
            log.Flush();
        }

        /// <summary>Called by GameApp on pause: the file is current before the OS can stop the process.</summary>
        public static void FlushNow()
        {
            if (Instance != null) Instance.Flush();
        }

        /// <summary>Called by GameApp on quit (in the editor, leaving play mode): the last write, then the hooks come off,
        /// so an editor that stays open logs nothing more to the file.</summary>
        public static void Shutdown()
        {
            DeviceLogService log = Instance;
            if (log == null) return;
            log.Flush();
            log.Unhook();
            Instance = null;
        }

        private void Flush()
        {
            string text;
            lock (_gate)
            {
                text = _buffer.Render(_header);
                _dirty = false;
                _sinceFlush = 0f;
            }
            try
            {
                lock (_writeGate) File.WriteAllText(_path, text);
            }
            catch (Exception)
            {
                lock (_gate) _dirty = true;
            }
        }
    }
}
