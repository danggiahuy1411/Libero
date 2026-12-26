using System.Net.Http;

namespace Libero.Services;

internal sealed class SessionHandler(IUserSessionService session, INavigationService navigation) : DelegatingHandler(new HttpClientHandler { AllowAutoRedirect = false })
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = session.Token;
        if (token != null)
            request.Headers.Authorization ??= new("Bearer", token);
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized && token != null)
        {
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                if (session.Token == token) await navigation.LogoutAsync();
            }).Task.Unwrap();
        }
        return response;
    }
}
