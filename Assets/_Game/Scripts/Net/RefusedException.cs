namespace LastEmber.Net
{
    /// <summary>The host put us out while joining: trying again will not help.</summary>
    public class RefusedException : System.Exception
    {
        public RefusedException(string message) : base(message) { }
    }
}
