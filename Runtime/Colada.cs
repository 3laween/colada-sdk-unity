using System;
using System.Threading;
using System.Threading.Tasks;
using ColadaSdk.Internal;
using UnityEngine;

namespace ColadaSdk
{
    /// <summary>
    /// The Colada SDK. Commands return straight away and can be called from any thread.
    /// Mistakes are logged, not thrown, unless <see cref="ColadaConfig.StrictMode"/> is on.
    /// </summary>
    public static class Colada
    {
        /// <summary>Version of this Unity package.</summary>
        public const string Version = "0.1.0";

        private static ColadaCore core;

        private static ColadaCore Core => core ??= CreateCore();

        /// <summary>True when Colada is running.</summary>
        public static bool IsInitialized => Core.IsInitialized;

        /// <summary>Colada's ID for this device, or null before it is known.</summary>
        public static string DeviceId => Core.DeviceId;

        /// <summary>The latest install source, or null if it is not known yet.</summary>
        public static ColadaAttribution Attribution => Core.Attribution;

        /// <summary>
        /// Raised on Unity's main thread when the install source is known. A late listener gets the
        /// latest result straight away.
        /// </summary>
        public static event Action<ColadaAttribution> AttributionResolved
        {
            add => Core.AddAttributionListener(value);
            remove => Core.RemoveAttributionListener(value);
        }

        /// <summary>Raised on Unity's main thread for each Colada log record.</summary>
        public static event Action<ColadaLogRecord> LogReceived
        {
            add => Core.LogReceived += value;
            remove => Core.LogReceived -= value;
        }

        /// <summary>
        /// Starts Colada. Call it once, as early as possible. If starting failed, calling it again
        /// retries.
        /// </summary>
        public static void Initialize(ColadaConfig config) => Core.Initialize(config);

        /// <summary>
        /// Sets the player. Call it after sign-up, after login and when a saved session is restored.
        /// </summary>
        /// <param name="userId">Your own ID for the player.</param>
        /// <param name="name">Optional.</param>
        /// <param name="email">Optional.</param>
        /// <param name="phoneNumber">Optional. International format, for example +9665...</param>
        public static void SetUser(string userId, string name = null, string email = null, string phoneNumber = null) =>
            Core.SetUser(userId, name, email, phoneNumber);

        /// <summary>Logs the player out.</summary>
        public static void ClearUser() => Core.ClearUser();

        /// <summary>Sends an event.</summary>
        /// <param name="coladaEvent">For example <c>ColadaEvent.Purchase(9.99, "SAR", "order_55")</c>.</param>
        /// <param name="eventId">
        /// Optional. Only needed if another tool sends the same event to the ad platforms.
        /// </param>
        public static void Track(ColadaEvent coladaEvent, string eventId = null) => Core.Track(coladaEvent, eventId);

        /// <summary>Sends waiting events now. Rarely needed.</summary>
        public static void Flush() => Core.Flush();

        /// <summary>
        /// Returns the place in the game that the player's link points to, once, then null. Works for
        /// links opened before the game was installed. A good time to call it is in
        /// <see cref="AttributionResolved"/>.
        /// </summary>
        public static Task<ColadaDeepLink> ConsumeDeferredDeepLinkAsync() => Core.ConsumeDeferredDeepLinkAsync();

        /// <summary>
        /// Passes a link yourself. Only needed when
        /// <see cref="ColadaConfig.AutomaticDeepLinkForwarding"/> is off.
        /// </summary>
        public static void HandleDeepLink(string url) => Core.HandleDeepLink(url);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            core = CreateCore();
            Application.deepLinkActivated -= OnLinkOpened;
            Application.deepLinkActivated += OnLinkOpened;
        }

        private static void OnLinkOpened(string url) => Core.OnLinkOpened(url);

        private static ColadaCore CreateCore() =>
            new ColadaCore(NativeBridge.Create(), SynchronizationContext.Current, WriteToConsole, () => Application.absoluteURL);

        private static void WriteToConsole(ColadaLogRecord record)
        {
            var text = "[Colada] " + record.Message + (record.Error == null ? "" : ": " + record.Error);
            var type = record.Level == ColadaLogLevel.Error ? LogType.Error
                : record.Level == ColadaLogLevel.Warn ? LogType.Warning
                : LogType.Log;
            Debug.LogFormat(type, LogOption.NoStacktrace, null, "{0}", text);
        }
    }
}
