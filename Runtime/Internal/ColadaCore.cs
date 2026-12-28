using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ColadaSdk.Internal
{
    internal sealed class ColadaCore
    {
        private const int MaxEventIdLength = 256;
        private const int MaxWaitingLinks = 5;

        private readonly INativeBridge native;
        private readonly SynchronizationContext mainContext;
        private readonly int mainThreadId = Thread.CurrentThread.ManagedThreadId;
        private readonly Action<ColadaLogRecord> console;
        private readonly Func<string> launchLink;

        private readonly List<string> waitingLinks = new List<string>();
        private readonly Dictionary<string, TaskCompletionSource<ColadaDeepLink>> linkRequests =
            new Dictionary<string, TaskCompletionSource<ColadaDeepLink>>();
        private bool forwardLinks;
        private bool launchLinkRead;
        private int lastRequestId;

        private volatile bool started;
        private volatile bool initialized;
        private volatile bool strictMode;
        private volatile string deviceId;
        private volatile ColadaAttribution attribution;
        private Action<ColadaAttribution> attributionResolved;

        internal ColadaCore(
            INativeBridge native,
            SynchronizationContext mainContext,
            Action<ColadaLogRecord> console,
            Func<string> launchLink = null)
        {
            this.launchLink = launchLink ?? (() => null);
            this.native = native;
            this.mainContext = mainContext;
            this.console = console;
        }

        internal event Action<ColadaLogRecord> LogReceived;

        internal bool IsInitialized => initialized;
        internal string DeviceId => deviceId;
        internal ColadaAttribution Attribution => attribution;

        internal void AddAttributionListener(Action<ColadaAttribution> listener) => OnMainThread(() =>
        {
            attributionResolved += listener;
            if (attribution != null) Notify(listener, attribution);
        });

        internal void RemoveAttributionListener(Action<ColadaAttribution> listener) =>
            OnMainThread(() => attributionResolved -= listener);

        internal void Initialize(ColadaConfig config)
        {
            strictMode = config != null && config.StrictMode;
            var problem = config == null ? "The settings are missing." : config.FindProblem();
            if (problem != null)
            {
                Fail(ColadaErrorCode.InvalidConfig, "Colada did not start. " + problem);
                return;
            }

            var forward = config.AutomaticDeepLinkForwarding;
            var json = Json.Write(new Dictionary<string, object>
            {
                ["publicTenantKey"] = config.PublicTenantKey,
                ["debug"] = config.Debug,
                ["existingDeviceId"] = config.ExistingDeviceId,
            });
            OnMainThread(() =>
            {
                if (started)
                {
                    Log(ColadaLogLevel.Warn, "Initialize was called again and ignored.");
                    return;
                }
                started = true;
                forwardLinks = forward;
                native.Initialize(json, OnMessage);
                ForwardWaitingLinks();
            });
        }

        internal void SetUser(string userId, string name, string email, string phoneNumber)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                Fail(ColadaErrorCode.InvalidConfig, "SetUser needs a user ID. Use ClearUser to log out.");
                return;
            }
            Call("SetUser", () => native.SetUser(userId, name, email, phoneNumber));
        }

        internal void ClearUser() => Call("ClearUser", native.ClearUser);

        internal void Track(ColadaEvent coladaEvent, string eventId)
        {
            var problem = coladaEvent == null ? "Track needs an event." : coladaEvent.Problem;
            if (problem != null)
            {
                Fail(ColadaErrorCode.InvalidEvent, problem + " The event was not sent.");
                return;
            }

            if (coladaEvent.Warning != null)
                Fail(ColadaErrorCode.InvalidEvent, coladaEvent.Warning, ColadaLogLevel.Warn);

            eventId = eventId?.Trim();
            if (eventId?.Length > MaxEventIdLength)
            {
                Fail(
                    ColadaErrorCode.InvalidEvent,
                    "The event ID is longer than " + MaxEventIdLength + " characters, so it is ignored.",
                    ColadaLogLevel.Warn);
                eventId = null;
            }

            var json = Json.Write(new Dictionary<string, object>
            {
                ["eventName"] = coladaEvent.Name,
                ["metadata"] = coladaEvent.Metadata,
                ["eventId"] = string.IsNullOrEmpty(eventId) ? null : eventId,
            });
            Call("Track", () => native.Track(json));
        }

        internal void Flush() => Call("Flush", native.Flush);

        internal void HandleDeepLink(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                Fail(ColadaErrorCode.InvalidEvent, "HandleDeepLink needs a link.");
                return;
            }
            Call("HandleDeepLink", () => native.HandleDeepLink(url));
        }

        internal void OnLinkOpened(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            if (started)
            {
                if (forwardLinks) native.HandleDeepLink(url);
                return;
            }
            waitingLinks.Remove(url);
            waitingLinks.Add(url);
            if (waitingLinks.Count > MaxWaitingLinks) waitingLinks.RemoveAt(0);
        }

        private void ForwardWaitingLinks()
        {
            var links = waitingLinks.ToList();
            waitingLinks.Clear();
            var first = launchLink();
            var isFirstRead = !launchLinkRead;
            launchLinkRead = true;
            if (!forwardLinks) return;
            if (isFirstRead && !string.IsNullOrEmpty(first))
            {
                if (!native.ClaimLaunchLink(first)) links.Remove(first);
                else if (!links.Contains(first)) links.Insert(0, first);
            }
            foreach (var link in links) native.HandleDeepLink(link);
        }

        internal Task<ColadaDeepLink> ConsumeDeferredDeepLinkAsync()
        {
            var answer = new TaskCompletionSource<ColadaDeepLink>();
            OnMainThread(() =>
            {
                if (!started)
                {
                    Log(ColadaLogLevel.Error, "ConsumeDeferredDeepLinkAsync was ignored. Call Initialize first.", ColadaErrorCode.NotInitialized);
                    answer.SetResult(null);
                    return;
                }
                if (!native.IsSupported)
                {
                    answer.SetResult(null);
                    return;
                }
                var id = (++lastRequestId).ToString();
                linkRequests[id] = answer;
                if (initialized) native.ConsumeDeferredDeepLink(id);
            });
            return answer.Task;
        }

        private void AnswerLinkRequest(string id, ColadaDeepLink link)
        {
            if (id == null || !linkRequests.TryGetValue(id, out var answer)) return;
            linkRequests.Remove(id);
            answer.SetResult(link);
        }

        private void Call(string command, Action action) => OnMainThread(() =>
        {
            if (started) action();
            else Log(ColadaLogLevel.Error, command + " was ignored. Call Initialize first.", ColadaErrorCode.NotInitialized);
        });

        private void OnMessage(string json) => mainContext.Post(_ => Handle(json), null);

        private void Handle(string json)
        {
            if (!(Json.Read(json) is Dictionary<string, object> message)) return;
            var data = message.GetObject("data") ?? new Dictionary<string, object>();

            switch (message.GetString("type"))
            {
                case "initialized":
                    deviceId = data.GetString("deviceId");
                    initialized = true;
                    foreach (var id in linkRequests.Keys.ToList()) native.ConsumeDeferredDeepLink(id);
                    break;

                case "initializeFailed":
                    started = false;
                    Log(ColadaLogLevel.Error, "Colada did not start. " + data.GetString("message"), ParseCode(data));
                    foreach (var id in linkRequests.Keys.ToList()) AnswerLinkRequest(id, null);
                    break;

                case "deepLink":
                    var found = data.GetObject("extras") != null;
                    AnswerLinkRequest(message.GetString("requestId"), found ? new ColadaDeepLink(data.GetStrings("extras")) : null);
                    break;

                case "attribution":
                    attribution = new ColadaAttribution(data);
                    if (attributionResolved == null) break;
                    foreach (var listener in attributionResolved.GetInvocationList())
                        Notify((Action<ColadaAttribution>)listener, attribution);
                    break;

                case "log":
                    Enum.TryParse(data.GetString("level"), true, out ColadaLogLevel level);
                    Log(level, data.GetString("message"), ParseCode(data), data.GetString("error"));
                    break;
            }
        }

        private static ColadaErrorCode? ParseCode(IReadOnlyDictionary<string, object> data) =>
            Enum.TryParse(data.GetString("code"), out ColadaErrorCode code) ? code : (ColadaErrorCode?)null;

        private void Fail(ColadaErrorCode code, string message, ColadaLogLevel level = ColadaLogLevel.Error)
        {
            if (strictMode) throw new ColadaException(code, message);
            OnMainThread(() => Log(level, message, code));
        }

        private void Log(ColadaLogLevel level, string message, ColadaErrorCode? code = null, string error = null)
        {
            var record = new ColadaLogRecord(level, message, error, code);
            console(record);
            if (LogReceived == null) return;
            foreach (var listener in LogReceived.GetInvocationList())
            {
                try { ((Action<ColadaLogRecord>)listener)(record); }
                catch (Exception e) { console(ListenerFailed(e)); }
            }
        }

        private void Notify(Action<ColadaAttribution> listener, ColadaAttribution result)
        {
            try { listener(result); }
            catch (Exception e) { console(ListenerFailed(e)); }
        }

        private static ColadaLogRecord ListenerFailed(Exception e) =>
            new ColadaLogRecord(ColadaLogLevel.Error, "A listener in the game threw an error", e.ToString());

        private void OnMainThread(Action action)
        {
            if (Thread.CurrentThread.ManagedThreadId == mainThreadId) action();
            else mainContext.Post(_ => action(), null);
        }
    }
}
