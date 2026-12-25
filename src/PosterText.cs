using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace KitsunePosters
{
    /// <summary>
    /// Text players see, in their own language (Config/Localization.csv, built
    /// from tools/loc). Reasons a picture can't be shared travel from the
    /// server, and into the logs, in English; each player's client looks up
    /// the sentence here and shows its own language's version.
    /// </summary>
    public static class PosterText
    {
        public const string OverMB = "over {0} MB";
        public const string Unreadable = "unreadable: {0}";
        public const string NotImage = "not a PNG or JPG the game can read";
        public const string NotScaled = "couldn't be scaled down";
        public const string StillOver = "still over {0} MB at {1}px";
        public const string SharingOff = "this server doesn't take shared images";
        public const string RemovedThat = "an admin removed that image";
        public const string TooBig = "it's too big";
        public const string SpaceFull = "the server's space for shared images is full";
        public const string TooMany = "too many at once, try again in a moment";
        public const string Damaged = "it arrived damaged";
        public const string Removed = "an admin removed it";
        public const string Nobody = "nobody shared it on this server";
        public const string Stopped = "the upload stopped part way";

        /// <summary>English reason (as above) to its localization key.</summary>
        public static readonly Dictionary<string, string> ReasonKeys = new Dictionary<string, string>
        {
            { OverMB, "kpostersWhyOver" },
            { Unreadable, "kpostersWhyUnreadable" },
            { NotImage, "kpostersWhyNotImage" },
            { NotScaled, "kpostersWhyScale" },
            { StillOver, "kpostersWhyStillOver" },
            { SharingOff, "kpostersWhyOff" },
            { RemovedThat, "kpostersWhyRemovedThat" },
            { TooBig, "kpostersWhyTooBig" },
            { SpaceFull, "kpostersWhyFull" },
            { TooMany, "kpostersWhyTooMany" },
            { Damaged, "kpostersWhyDamaged" },
            { Removed, "kpostersWhyRemoved" },
            { Nobody, "kpostersWhyNobody" },
            { Stopped, "kpostersWhyStopped" },
        };

        public static string Get(string _key) => Localization.Get(_key);

        public static string Get(string _key, params object[] _args)
        {
            string text = Localization.Get(_key);
            try { return string.Format(text, _args); }
            catch (System.FormatException) { return text; }
        }

        /// <summary>An English reason in the player's language, or as it came when it isn't one of ours.</summary>
        public static string Reason(string _english)
        {
            if (string.IsNullOrEmpty(_english))
            {
                return "";
            }
            foreach (var pair in ReasonKeys)
            {
                string pattern = "^" + Regex.Replace(Regex.Escape(pair.Key), @"\\\{\d\}", "(.+)") + "$";
                var match = Regex.Match(_english, pattern, RegexOptions.Singleline);
                if (!match.Success)
                {
                    continue;
                }
                var args = new object[match.Groups.Count - 1];
                for (int i = 0; i < args.Length; i++)
                {
                    args[i] = match.Groups[i + 1].Value;
                }
                return Get(pair.Value, args);
            }
            return _english;
        }

        /// <summary>
        /// The server writes "[blocked: host]" into a sign in English, for
        /// everyone; this is how that text reads on this player's board.
        /// </summary>
        public static string Board(string _text)
        {
            return string.IsNullOrEmpty(_text) || _text.IndexOf("[blocked: ") < 0
                ? _text
                : Regex.Replace(_text, @"\[blocked: ([^\]\s]+)\]", m => "[" + Get("kpostersBlocked", m.Groups[1].Value) + "]");
        }
    }
}
