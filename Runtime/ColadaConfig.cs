using System.Text.RegularExpressions;

namespace ColadaSdk
{
    /// <summary>Settings for <see cref="Colada.Initialize"/>.</summary>
    public sealed class ColadaConfig
    {
        private const string PublicPrefix = "pk_live_";

        public ColadaConfig(string publicTenantKey)
        {
            PublicTenantKey = publicTenantKey;
        }

        /// <summary>Your public key: pk_live_ followed by 64 hex characters.</summary>
        public string PublicTenantKey { get; }

        /// <summary>Shows detailed logs.</summary>
        public bool Debug { get; set; }

        /// <summary>Throws a <see cref="ColadaException"/> on mistakes. For development only.</summary>
        public bool StrictMode { get; set; }

        /// <summary>Keeps a device ID from an older attribution tool.</summary>
        public string ExistingDeviceId { get; set; }

        /// <summary>
        /// Colada reads the links that open the game by itself. Turn it off to pass them yourself
        /// with <see cref="Colada.HandleDeepLink"/>.
        /// </summary>
        public bool AutomaticDeepLinkForwarding { get; set; } = true;

        internal string FindProblem()
        {
            if (string.IsNullOrWhiteSpace(PublicTenantKey)) return "The public key is missing.";
            if (PublicTenantKey.StartsWith("sk_live_"))
                return "This is a SECRET key. Never put it in a game, because anyone can extract it. Use the public key (pk_live_...).";
            if (!Regex.IsMatch(PublicTenantKey, "^" + PublicPrefix + "[0-9a-fA-F]{64}\\z"))
                return "The public key must be pk_live_ followed by 64 hex characters.";
            if (ExistingDeviceId != null && string.IsNullOrWhiteSpace(ExistingDeviceId))
                return "ExistingDeviceId is blank. Leave it out if you don't have one.";
            return null;
        }
    }
}
