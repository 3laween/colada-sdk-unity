using System;

namespace ColadaSdk
{
    public enum ColadaLogLevel
    {
        Debug,
        Info,
        Warn,
        Error,
    }

    /// <summary>One message from Colada.</summary>
    public sealed class ColadaLogRecord
    {
        internal ColadaLogRecord(ColadaLogLevel level, string message, string error = null, ColadaErrorCode? code = null)
        {
            Level = level;
            Message = message;
            Error = error;
            Code = code;
        }

        public ColadaLogLevel Level { get; }
        public string Message { get; }

        /// <summary>Technical details, or null.</summary>
        public string Error { get; }

        /// <summary>The cause, or null when it is not known.</summary>
        public ColadaErrorCode? Code { get; }
    }

    public enum ColadaErrorCode
    {
        NotInitialized,
        InvalidConfig,
        InvalidEvent,
        Rejected,
        DeliveryFailed,
        Network,
        TokenExpired,
        DeviceIdentityUnavailable,
        TrackingBlocked,
    }

    /// <summary>A mistake in how Colada is used. Only thrown when strict mode is on.</summary>
    public sealed class ColadaException : Exception
    {
        internal ColadaException(ColadaErrorCode code, string message) : base(message)
        {
            Code = code;
        }

        public ColadaErrorCode Code { get; }
    }
}
