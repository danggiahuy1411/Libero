using System.Net.Http;
using Libero.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Text;

namespace Libero.Services;

public class NavigationService : INavigationService
{
    private readonly IServiceProvider _serviceProvider;

    public BaseViewModel? CurrentViewModel { get; private set; }

    public event Action? CurrentViewModelChanged;

    public NavigationService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task LogoutAsync()
    {
        var session = _serviceProvider.GetRequiredService<IUserSessionService>();
        var token = session.Token;
        session.Reset();
        _serviceProvider.GetRequiredService<CustomerCartViewModel>().ClearCartCommand.Execute(null);
        NavigateTo<LoginSignupViewModel>();
        if (token == null) return;

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout");
        request.Headers.Authorization = new("Bearer", token);
        try
        {
            using var response = await _serviceProvider.GetRequiredService<HttpClient>().SendAsync(request, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            System.Diagnostics.Trace.TraceWarning("Server logout unavailable. Local session cleared.");
        }
    }

    public void NavigateTo<T>() where T : BaseViewModel
    {
        CurrentViewModel = _serviceProvider.GetRequiredService<T>();
        CurrentViewModelChanged?.Invoke();
    }
}