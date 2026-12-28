using System.Collections.Generic;
using System.Linq;

namespace ColadaSdk
{
    /// <summary>An event for <see cref="Colada.Track"/>.</summary>
    public sealed class ColadaEvent
    {
        private ColadaEvent(string name, Dictionary<string, object> metadata = null, string problem = null, string warning = null)
        {
            Name = name;
            Metadata = metadata ?? new Dictionary<string, object>();
            Problem = problem;
            Warning = warning;
        }

        public string Name { get; }

        internal IReadOnlyDictionary<string, object> Metadata { get; }

        internal string Problem { get; }

        internal string Warning { get; }

        /// <summary>A completed payment. Send it after the payment succeeds.</summary>
        /// <param name="amount">For example 9.99.</param>
        /// <param name="currency">For example SAR.</param>
        /// <param name="orderId">Your ID for the order. Use a different one for every order.</param>
        public static ColadaEvent Purchase(double amount, string currency, string orderId)
        {
            var problem = FindPriceProblem("Purchase", amount, currency);
            if (problem == null && string.IsNullOrWhiteSpace(orderId)) problem = "Purchase needs an order ID.";

            return new ColadaEvent(
                "Purchase",
                new Dictionary<string, object> { ["amount"] = amount, ["currency"] = currency, ["orderId"] = orderId },
                problem);
        }

        /// <summary>A started subscription.</summary>
        public static ColadaEvent Subscribe(double amount, string currency) => new ColadaEvent(
            "Subscribe",
            new Dictionary<string, object> { ["amount"] = amount, ["currency"] = currency },
            FindPriceProblem("Subscribe", amount, currency));

        /// <summary>A new account. Pass only what the player entered.</summary>
        /// <param name="phoneNumber">International format, for example +9665...</param>
        /// <param name="userMetadata">
        /// Extra details saved on the player's profile. Keys can't be empty or contain $ or a dot.
        /// </param>
        public static ColadaEvent CompleteRegistration(
            string name = null,
            string email = null,
            string phoneNumber = null,
            IReadOnlyDictionary<string, string> userMetadata = null)
        {
            var metadata = new Dictionary<string, object>();
            if (!string.IsNullOrWhiteSpace(name)) metadata["name"] = name;
            if (!string.IsNullOrWhiteSpace(email)) metadata["email"] = email;
            if (!string.IsNullOrWhiteSpace(phoneNumber)) metadata["phoneNumber"] = phoneNumber;
            if (userMetadata == null) return new ColadaEvent("CompleteRegistration", metadata);

            var allowed = userMetadata
                .Where(pair => pair.Value != null && IsAllowedKey(pair.Key))
                .ToDictionary(pair => pair.Key, pair => (object)pair.Value);
            if (allowed.Count > 0) metadata["userMetadata"] = allowed;

            var refused = userMetadata.Keys.Where(key => !IsAllowedKey(key)).ToList();
            return new ColadaEvent("CompleteRegistration", metadata, null, refused.Count == 0
                ? null
                : "These userMetadata keys are not allowed and were left out: \"" + string.Join("\", \"", refused) + "\".");
        }

        /// <summary>The player logged in. Don't send it when a saved session is restored.</summary>
        public static ColadaEvent Login() => new ColadaEvent("Login");

        public static ColadaEvent AddToCart() => new ColadaEvent("AddToCart");

        public static ColadaEvent InitiateCheckout() => new ColadaEvent("InitiateCheckout");

        public static ColadaEvent ViewContent() => new ColadaEvent("ViewContent");

        public static ColadaEvent PlaceAnOrder() => new ColadaEvent("PlaceAnOrder");

        public static ColadaEvent Search() => new ColadaEvent("Search");

        private static string FindPriceProblem(string name, double amount, string currency)
        {
            if (double.IsNaN(amount) || double.IsInfinity(amount)) return name + " needs a real number as the amount.";
            return string.IsNullOrWhiteSpace(currency) ? name + " needs a currency." : null;
        }

        private static bool IsAllowedKey(string key) =>
            key.Length > 0 && key.IndexOfAny(new[] { '$', '.', '\0' }) < 0 &&
            key != "__proto__" && key != "prototype" && key != "constructor";
    }
}
