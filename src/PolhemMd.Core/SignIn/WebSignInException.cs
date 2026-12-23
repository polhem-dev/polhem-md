namespace PolhemMd.SignIn;

/// <summary>A sign-in through the sign-in service failed; the message says why in the user's language.</summary>
public sealed class WebSignInException : Exception
{
    internal WebSignInException(bool signInNeeded, string message, Exception? inner = null)
        : base(message, inner) => SignInNeeded = signInNeeded;

    /// <summary>Whether the user has to connect again; otherwise trying later may work.</summary>
    internal bool SignInNeeded { get; }
}
