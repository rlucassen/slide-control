using System.Net;

namespace SlideControl.Core.Http;

/// <summary>Thrown when a Slide device responds with a failure — bad device code, unreachable, malformed reply, etc.</summary>
public sealed class SlideApiException : Exception
{
    public HttpStatusCode? StatusCode { get; }

    public SlideApiException(string message, HttpStatusCode? statusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }
}
