using FuelAnalysisBackend.Models;

namespace FuelAnalysisBackend.Services
{
    public interface IAuthService
    {
        Task<AuthResponse> LoginAsync(LoginRequest request);
        Task<AuthResponse> RegisterAsync(RegisterRequest request);
        string GenerateJwtToken(User user);
    }
} 