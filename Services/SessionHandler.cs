using System.Net.Http;

namespace Libero.Services;

internal sealed class SessionHandler(IUserSessionService session) : DelegatingHandler(new HttpClientHandler())
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (session.Token is { } token)
            request.Headers.Authorization ??= new("Bearer", token);
        return base.SendAsync(request, cancellationToken);
    }
}
