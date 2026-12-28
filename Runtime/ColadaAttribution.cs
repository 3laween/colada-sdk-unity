using System.Collections.Generic;
using ColadaSdk.Internal;

namespace ColadaSdk
{
    /// <summary>Where the install came from.</summary>
    public sealed class ColadaAttribution
    {
        internal ColadaAttribution(IReadOnlyDictionary<string, object> data)
        {
            Matched = data.GetBool("matched");
            UtmSource = data.GetString("utmSource");
            UtmCampaign = data.GetString("utmCampaign");
            UtmMedium = data.GetString("utmMedium");
            UtmContent = data.GetString("utmContent");
            UtmTerm = data.GetString("utmTerm");
            ClickId = data.GetString("clickId");
            AttributionId = data.GetString("attributionId");
            Extras = data.GetStrings("extras");
            var link = data.GetObject("deferredDeepLink");
            if (link != null) DeferredDeepLink = new ColadaDeepLink(link.GetStrings("extras"));
        }

        /// <summary>False means an organic install, not an error.</summary>
        public bool Matched { get; }
        public string UtmSource { get; }
        public string UtmCampaign { get; }
        public string UtmMedium { get; }
        public string UtmContent { get; }
        public string UtmTerm { get; }
        public string ClickId { get; }
        public string AttributionId { get; }
        public ColadaDeepLink DeferredDeepLink { get; }
        public IReadOnlyDictionary<string, string> Extras { get; }
    }

    /// <summary>The place in the game a link points to.</summary>
    public sealed class ColadaDeepLink
    {
        internal ColadaDeepLink(IReadOnlyDictionary<string, string> extras)
        {
            Extras = extras;
        }

        public IReadOnlyDictionary<string, string> Extras { get; }

        /// <summary>True when there is a place to open.</summary>
        public bool HasDestination => Extras.Count > 0;
    }
}
