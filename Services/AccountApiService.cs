using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using Libero.Shared.DTOs;

namespace Libero.Services;

public class AccountApiService : IAccountApiService
{
    private readonly HttpClient _httpClient;

    public AccountApiService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task RegisterAsync(RegisterRequestDto request)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/auth/register", request);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new HttpRequestException(
                "Tên đăng nhập hoặc số điện thoại đã tồn tại.",
                null,
                response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
    }

    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/auth/login", request);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new HttpRequestException("Sai tài khoản hoặc mật khẩu", null, HttpStatusCode.Unauthorized);
        }

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
        return result ?? throw new InvalidOperationException("Dữ liệu trả về rỗng.");
    }

    public async Task UpdateProfileAsync(int userId, UpdateProfileRequestDto request)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/auth/{userId}/profile", request);
        response.EnsureSuccessStatusCode();
    }

    public async Task ChangePasswordAsync(int userId, ChangePasswordRequestDto request)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/auth/{userId}/password", request);
        response.EnsureSuccessStatusCode();
    }
}
