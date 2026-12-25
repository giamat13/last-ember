namespace LastEmber.Net
{
    /// <summary>The world needs another version of the game than this one.</summary>
    public class DifferentVersionException : System.Exception
    {
        public readonly string Theirs;
        public DifferentVersionException(string theirs) : base(LastEmber.Core.Loc.Get("coop.version")) => Theirs = theirs;
    }
}
