using Libero.Shared.DTOs;

namespace Libero.Services;

public interface IAccountApiService
{
    Task RegisterAsync(RegisterRequestDto request);
    Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
}
