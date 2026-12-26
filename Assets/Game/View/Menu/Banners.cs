using System.Text;

namespace AgeOfVillages.View
{
    /// <summary>The name a player gives a faction of their own in the campaign.</summary>
    public static class Banners
    {
        public const int MaxName = 20;
        public const string DefaultName = "The Homesteaders";

        /// <summary>A typed name as the game keeps it: letters and single spaces only, at most <see cref="MaxName"/>; "" when nothing is left.</summary>
        public static string Clean(string typed)
        {
            var sb = new StringBuilder();
            if (typed != null)
                foreach (char c in typed)
                {
                    if (sb.Length >= MaxName) break;
                    if (char.IsLetter(c)) sb.Append(c);
                    else if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                }
            return sb.ToString().Trim();
        }

        /// <summary>The name shown: the cleaned one, or the default when it is empty.</summary>
        public static string NameOr(string typed) { string n = Clean(typed); return n.Length > 0 ? n : DefaultName; }
    }
}
